using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Infrastructure.Identity;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// CT-13-019 (correction du point d'arrêt 2) : les consommateurs <c>patient.identity-sync.*</c> de bout en bout, sur le courtier RabbitMQ réel (événements publiés par l'outbox de l'API) et le
/// Keycloak réel du dépôt (realm <c>patients</c> importé, simulateur de SMS activé comme dans <c>docker-compose.yml</c>) : effets dans Keycloak, claim <c>patient_id</c> d'un jeton réellement
/// émis par le parcours OTP, fermeture d'une session réellement ouverte, Keycloak indisponible (reprises puis file morte) et rejeu depuis la file morte sans effet de bord.
/// L'exchange est propre au test (jamais <c>healthy.exchange</c>) ; les files de synchronisation ont des noms fixes, nettoyés avant et après.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class IdentitySyncBrokerKeycloakTests(PostgreSqlFixture postgres, PatientKeycloakFixture keycloak, RabbitMqFixture rabbit)
    : IClassFixture<PatientKeycloakFixture>, IClassFixture<RabbitMqFixture>
{
    private const string Me = "/api/v1/patients/me";

    private static readonly (string Queue, string RoutingKey)[] Subscriptions =
    [
        ("patient.identity-sync.registered", "patient.registered"),
        ("patient.identity-sync.phone-changed", "patient.phone-changed"),
        ("patient.identity-sync.deletion-requested", "patient.deletion-requested"),
        ("patient.identity-sync.account-deleted", "patient.account-deleted")
    ];

    private static int _counter = 100;

    private static string NextPhone() => "+22501" + Interlocked.Increment(ref _counter).ToString("D8");

    private static readonly string[] AllQueues =
        [.. Subscriptions.SelectMany(s => new[] { s.Queue, s.Queue + ".dlq", s.Queue + ".retry.200ms" })];

    [Fact]
    public async Task Given_PatientRegisteredOnTheBroker_When_TheConsumerRuns_Then_PatientIdIsInKeycloakAndInTheNextIssuedToken()
    {
        await using var scenario = await Scenario.StartAsync(postgres, rabbit, keycloak.BaseUrl);
        var phone = NextPhone();

        // Première connexion par OTP : le compte Keycloak est créé, le jeton ne porte pas encore patient_id.
        var first = await new OtpBrowser(keycloak.BaseUrl).LoginAsync(phone);
        first.Claims.TryGetProperty("patient_id", out _).ShouldBeFalse();
        var subject = first.Claims.GetProperty("sub").GetString()!;

        // Premier appel de l'API (profil) : patient.registered passe par l'outbox puis le courtier ; le consommateur pose l'attribut.
        var patientId = await scenario.RegisterAsync(subject, phone);
        await Eventually.AssertAsync(
            async () => (await keycloak.ReadUserAsync(subject))!.Attributes.GetValueOrDefault("patient_id") == patientId.ToString(), TimeSpan.FromSeconds(60));

        // Le jeton réellement émis à la connexion suivante porte le claim patient_id (mapper du realm).
        var second = await new OtpBrowser(keycloak.BaseUrl).LoginAsync(phone);
        second.Claims.GetProperty("patient_id").GetString().ShouldBe(patientId.ToString());
        second.Claims.GetProperty("sub").GetString().ShouldBe(subject);
        (await scenario.DeadLetterDepthAsync()).ShouldBe(0u);
    }

    [Fact]
    public async Task Given_RealSessionAndPhoneDeletionEvents_When_ConsumersRun_Then_PhoneChangesSessionIsClosedAndKeycloakAccountIsDeleted()
    {
        await using var scenario = await Scenario.StartAsync(postgres, rabbit, keycloak.BaseUrl);
        var phone = NextPhone();
        var browser = new OtpBrowser(keycloak.BaseUrl);
        var tokens = await browser.LoginAsync(phone);
        var subject = tokens.Claims.GetProperty("sub").GetString()!;
        var patientId = await scenario.RegisterAsync(subject, phone);
        await Eventually.AssertAsync(
            async () => (await keycloak.ReadUserAsync(subject))!.Attributes.GetValueOrDefault("patient_id") == patientId.ToString(), TimeSpan.FromSeconds(60));
        (await keycloak.ReadUserAsync(subject))!.SessionCount.ShouldBeGreaterThan(0, "the OTP sign-in must have opened a real session");

        // Support : changement de numéro -> patient.phone-changed : nom d'utilisateur et téléphone changés, toutes les sessions fermées.
        var newPhone = NextPhone();
        var change = await scenario.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{patientId}/phone", new { newPhone, identityCheck = "CNI vérifiée" });
        change.StatusCode.ShouldBe(HttpStatusCode.OK, await change.Content.ReadAsStringAsync());
        await Eventually.AssertAsync(
            async () => (await keycloak.ReadUserAsync(subject)) is { } user && user.Username == newPhone && user.Attributes.GetValueOrDefault("phone_number") == newPhone && user.SessionCount == 0,
            TimeSpan.FromSeconds(60));
        (await browser.RefreshAsync(tokens.RefreshToken)).Status.ShouldBe(HttpStatusCode.BadRequest, "the refresh token of the closed session must be refused");

        // Demande de suppression -> patient.deletion-requested (sessions fermées), puis exécution à l'échéance -> patient.account-deleted : le compte Keycloak est supprimé.
        var patient = scenario.Caller(subject, newPhone, patientId);
        (await scenario.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await Eventually.AssertAsync(async () => (await scenario.Queued("patient.identity-sync.deletion-requested")) == 0u, TimeSpan.FromSeconds(30));
        scenario.Clock.Advance(TimeSpan.FromDays(31));
        (await scenario.NewRunner().RunOnceAsync(default)).ShouldBe(1);
        await Eventually.AssertAsync(async () => await keycloak.ReadUserAsync(subject) is null, TimeSpan.FromSeconds(60));
        (await scenario.DeadLetterDepthAsync()).ShouldBe(0u);
    }

    [Fact]
    public async Task Given_OlderPhoneChangedReplayedOnTheBroker_When_TheConsumerRuns_Then_KeycloakKeepsTheCurrentPhoneOfTheDatabase()
    {
        await using var scenario = await Scenario.StartAsync(postgres, rabbit, keycloak.BaseUrl);
        using var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        const string queue = "patient.identity-sync.phone-changed";
        var phone = NextPhone();
        var subject = await keycloak.CreateUserAsync(phone);
        var patientId = await scenario.RegisterAsync(subject, phone);

        // X -> Y puis Y -> Z, tous deux appliqués à Keycloak.
        var phoneY = NextPhone();
        var phoneZ = NextPhone();
        (await scenario.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{patientId}/phone", new { newPhone = phoneY, identityCheck = "CNI vérifiée" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        await Eventually.AssertAsync(async () => (await keycloak.ReadUserAsync(subject))?.Username == phoneY, TimeSpan.FromSeconds(60));
        (await scenario.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{patientId}/phone", new { newPhone = phoneZ, identityCheck = "CNI vérifiée" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        await Eventually.AssertAsync(async () => (await keycloak.ReadUserAsync(subject))?.Username == phoneZ, TimeSpan.FromSeconds(60));

        // Rejeu tardif de l'événement X -> Y (nouveau MessageId) : la base porte Z, Keycloak doit le garder.
        var stale = (await scenario.Database.OutboxPayloadsAsync("patient.phone-changed")).First(p => p.Contains(phoneY[1..]) && !p.Contains(phoneZ[1..]));
        var baseline = (await management.GetQueueCountsAsync(queue)).Acknowledged;
        await scenario.Client.PublishRawAsync(scenario.Names.Exchange, "patient.phone-changed", stale, Guid.NewGuid().ToString());
        await management.WaitForAcknowledgementAsync(queue, TimeSpan.FromSeconds(60), baseline + 1);

        var user = (await keycloak.ReadUserAsync(subject))!;
        user.Username.ShouldBe(phoneZ);
        user.Attributes.GetValueOrDefault("phone_number").ShouldBe(phoneZ);
        (await scenario.DeadLetterDepthAsync()).ShouldBe(0u);
    }

    [Fact]
    public async Task Given_RealSession_When_LogoutAllSessionsIsCalled_Then_TheRefreshTokenIsRefusedAfterHavingWorked()
    {
        var phone = NextPhone();
        var browser = new OtpBrowser(keycloak.BaseUrl);
        var tokens = await browser.LoginAsync(phone);
        var subject = tokens.Claims.GetProperty("sub").GetString()!;
        (await keycloak.ReadUserAsync(subject))!.SessionCount.ShouldBe(1);

        // Session réellement ouverte : le jeton de rafraîchissement est accepté.
        var refreshed = await browser.RefreshAsync(tokens.RefreshToken);
        refreshed.Status.ShouldBe(HttpStatusCode.OK, refreshed.Body);
        var refreshToken = JsonDocument.Parse(refreshed.Body).RootElement.GetProperty("refresh_token").GetString()!;

        await Admin(keycloak.BaseUrl).LogoutAllSessionsAsync(subject);

        (await keycloak.ReadUserAsync(subject))!.SessionCount.ShouldBe(0);
        var refused = await browser.RefreshAsync(refreshToken);
        refused.Status.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(refused.Body).RootElement.GetProperty("error").GetString().ShouldBe("invalid_grant");
    }

    [Fact]
    public async Task Given_KeycloakDown_When_RegisteredIsConsumed_Then_RetriedThenDeadLetteredAndReplayedFromTheDlqAppliesTheEffectExactlyOnce()
    {
        var phone = NextPhone();
        var subject = await keycloak.CreateUserAsync(phone);
        await using var proxy = TcpProxy.StartNew(keycloak.BaseUrl);
        await using var scenario = await Scenario.StartAsync(postgres, rabbit, proxy.BaseUrl);
        using var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        const string queue = "patient.identity-sync.registered";

        // Keycloak est indisponible (connexion refusée) quand patient.registered est consommé : une reprise (délai 200 ms), puis la file morte.
        proxy.Stop();
        var patientId = await scenario.RegisterAsync(subject, phone);
        await Eventually.AssertAsync(async () => await scenario.Queued(queue + ".dlq") >= 1u, TimeSpan.FromSeconds(60));
        var deadLettered = (await scenario.Client.GetMessageAsync(queue + ".dlq", TimeSpan.FromSeconds(10)))!;
        deadLettered.ShouldNotBeNull();
        deadLettered.Properties.Headers!["x-retry-count"].ShouldBe(1);
        (await keycloak.ReadUserAsync(subject))!.Attributes.ContainsKey("patient_id").ShouldBeFalse("nothing may be applied while Keycloak is down");
        proxy.RequestLines.ShouldBeEmpty();

        // Keycloak revenu : rejeu du message de la file morte (même corps, même routing key, même MessageId, sans en-tête de retry).
        proxy.Start();
        var baseline = (await management.GetQueueCountsAsync(queue)).Acknowledged;
        await ReplayAsync(scenario, deadLettered);
        await management.WaitForAcknowledgementAsync(queue, TimeSpan.FromSeconds(60), baseline + 1);
        (await keycloak.ReadUserAsync(subject))!.Attributes["patient_id"].ShouldBe(patientId.ToString());
        var userPath = $"/admin/realms/{PatientKeycloakFixture.Realm}/users/{subject} ";
        int Calls(string verb) => proxy.RequestLines.Count(line => line.StartsWith($"{verb} {userPath}", StringComparison.Ordinal));
        Calls("GET").ShouldBe(1);
        Calls("PUT").ShouldBe(1);

        // Deux rejeux de plus avec le même MessageId : le message est déjà traité, aucun appel de plus n'atteint Keycloak.
        for (var replay = 0; replay < 2; replay++)
        {
            baseline = (await management.GetQueueCountsAsync(queue)).Acknowledged;
            await ReplayAsync(scenario, deadLettered);
            await management.WaitForAcknowledgementAsync(queue, TimeSpan.FromSeconds(60), baseline + 1);
        }

        Calls("GET").ShouldBe(1);
        Calls("PUT").ShouldBe(1);
        (await scenario.Queued(queue + ".dlq")).ShouldBe(0u);
        (await keycloak.ReadUserAsync(subject))!.Attributes["patient_id"].ShouldBe(patientId.ToString());
    }

    private static Task ReplayAsync(Scenario scenario, ReceivedMessage deadLettered) =>
        scenario.Client.PublishRawAsync(scenario.Names.Exchange, "patient.registered", deadLettered.Body, deadLettered.Properties.MessageId);

    private static KeycloakPatientIdentityAdmin Admin(string baseUrl) =>
        new(new HttpClient(), Options.Create(new KeycloakAdminOptions { BaseUrl = baseUrl, Realm = PatientKeycloakFixture.Realm, ClientId = PatientKeycloakFixture.AdminClientId, ClientSecret = PatientKeycloakFixture.AdminClientSecret }), TimeProvider.System, NullLogger<KeycloakPatientIdentityAdmin>.Instance);

    /// <summary>API Patient (base migrée, courtier et Keycloak réels), files de synchronisation prédéclarées sur l'exchange du test.</summary>
    private sealed class Scenario : IAsyncDisposable
    {
        private readonly BrokerFactory _factory;

        private Scenario(PatientDatabase database, SettableTimeProvider clock, BrokerFactory factory, RabbitMqTestClient client, MessagingTestNames names)
        {
            Database = database;
            Clock = clock;
            _factory = factory;
            Client = client;
            Names = names;
            Http = factory.CreateClient();
        }

        public PatientDatabase Database { get; }

        public SettableTimeProvider Clock { get; }

        public RabbitMqTestClient Client { get; }

        public MessagingTestNames Names { get; }

        private HttpClient Http { get; }

        public static async Task<Scenario> StartAsync(PostgreSqlFixture postgres, RabbitMqFixture rabbit, string keycloakBaseUrl)
        {
            var names = MessagingTestNames.Create();
            var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
            await client.CleanupAsync(names.Exchange, AllQueues);
            // Files pré-déclarées avec les arguments de l'hôte consommateur (DLX partagé) : un message publié avant que l'hôte ne lie ses files ne serait pas perdu.
            foreach (var (queue, routingKey) in Subscriptions)
            {
                await client.DeclareBoundQueueAsync(names.Exchange, queue, routingKey, new Dictionary<string, object?>
                {
                    ["x-dead-letter-exchange"] = "healthy.dlx",
                    ["x-dead-letter-routing-key"] = queue + ".dlq"
                });
            }

            var database = await PatientDatabase.CreateAsync(postgres);
            var clock = new SettableTimeProvider(DateTimeOffset.UtcNow);
            var factory = new BrokerFactory(database, clock, rabbit.ConnectionString, names.Exchange, keycloakBaseUrl);
            var scenario = new Scenario(database, clock, factory, client, names);
            // Démarre l'hôte (consommateurs et outbox).
            _ = factory.Services;
            return scenario;
        }

        public TestCaller Caller(string subject, string phone, Guid patientId) => new TestCaller(subject, "patient", Phone: phone, PatientId: patientId);

        public async Task<Guid> RegisterAsync(string subject, string phone)
        {
            var response = await SendAsync(
                new TestCaller(subject, "patient", Phone: phone), HttpMethod.Put, Me, new { firstName = "Awa", lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        public async Task<HttpResponseMessage> SendAsync(TestCaller caller, HttpMethod method, string url, object? body = null)
        {
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Add("X-Test-Sub", caller.Subject);
            request.Headers.Add("X-Test-Roles", caller.Roles);
            if (caller.PlatformRoles.Length > 0)
                request.Headers.Add("X-Test-Platform-Roles", caller.PlatformRoles);
            if (caller.Phone is not null)
                request.Headers.Add("X-Test-Phone", caller.Phone);
            if (caller.PatientId is { } id)
                request.Headers.Add("X-Test-Patient-Id", id.ToString());
            if (body is not null)
                request.Content = JsonContent.Create(body);
            return await Http.SendAsync(request);
        }

        public AccountDeletionHostedService NewRunner() => new(
            _factory.Services.GetRequiredService<IServiceScopeFactory>(),
            _factory.Services.GetRequiredService<IEstablishmentContextAccessor>(),
            Clock,
            NullLogger<AccountDeletionHostedService>.Instance);

        public Task<uint> Queued(string queue) => Client.GetQueueDepthAsync(queue);

        public async Task<uint> DeadLetterDepthAsync()
        {
            uint total = 0;
            foreach (var (queue, _) in Subscriptions)
                total += await Client.GetQueueDepthAsync(queue + ".dlq");
            return total;
        }

        public async ValueTask DisposeAsync()
        {
            Http.Dispose();
            await _factory.DisposeAsync();
            await Client.CleanupAsync(Names.Exchange, AllQueues);
            await Client.DisposeAsync();
        }
    }

    /// <summary>
    /// API Patient sous <c>healthy_app</c> avec le courtier réel (exchange unique), la tâche de suppression manuelle, l'horloge injectée et Keycloak réel (ou son relais). Les reprises du
    /// consommateur sont ramenées à une seule de 200 ms pour atteindre la file morte sans attendre les paliers par défaut (5 s, 30 s, 2 min) ; abonnements et magasin d'idempotence inchangés.
    /// </summary>
    private sealed class BrokerFactory(PatientDatabase database, TimeProvider clock, string rabbitConnectionString, string exchange, string keycloakBaseUrl)
        : ApiFactoryBase<Program, PatientDbContext>(database.AppConnectionString, rabbitConnectionString, exchange)
    {
        protected override bool UseTestAuthentication => false;

        protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(database.AdminConnectionString);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Patient:AccountDeletion:Enabled", "false");
            builder.UseSetting("OutboxProcessor:IntervalSeconds", "1");
            builder.UseSetting("Keycloak:Admin:Provider", "Http");
            builder.UseSetting("Keycloak:Admin:BaseUrl", keycloakBaseUrl);
            builder.UseSetting("Keycloak:Admin:Realm", PatientKeycloakFixture.Realm);
            builder.UseSetting("Keycloak:Admin:ClientId", PatientKeycloakFixture.AdminClientId);
            builder.UseSetting("Keycloak:Admin:ClientSecret", PatientKeycloakFixture.AdminClientSecret);

            builder.ConfigureTestServices(services =>
            {
                var original = services.Where(d => d.ServiceType == typeof(IntegrationEventConsumerOptions)).Select(d => (IntegrationEventConsumerOptions)d.ImplementationInstance!).Single();
                services.RemoveAll<IntegrationEventConsumerOptions>();
                services.AddSingleton(new IntegrationEventConsumerOptions
                {
                    Subscriptions = original.Subscriptions,
                    MaxRetryCount = 1,
                    RetryDelays = [TimeSpan.FromMilliseconds(200)],
                    UseDeadLetterQueue = original.UseDeadLetterQueue,
                    DeadLetterQueueSuffix = original.DeadLetterQueueSuffix,
                    UseIdempotency = original.UseIdempotency,
                    ProcessedMessageStoreType = original.ProcessedMessageStoreType
                });
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock);
                services.AddAuthentication(options =>
                    {
                        options.DefaultScheme = AccountsTestAuthenticationHandler.SchemeName;
                        options.DefaultAuthenticateScheme = AccountsTestAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = AccountsTestAuthenticationHandler.SchemeName;
                        options.DefaultForbidScheme = AccountsTestAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, AccountsTestAuthenticationHandler>(AccountsTestAuthenticationHandler.SchemeName, _ => { });
            });
        }
    }
}
