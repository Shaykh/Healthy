using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Infrastructure.Persistence;
using Healthy.Payment.Infrastructure.Provider;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Healthy.Payment.IntegrationTests.Infrastructure;

/// <summary>Horloge pilotée par le test : aucun résultat ne dépend du jour ni de l'heure réels.</summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public DateTime UtcNow => _now.UtcDateTime;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>Journaux de l'hôte, pour vérifier qu'aucun numéro, référence ni motif n'y paraît.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<string> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void Dispose()
    {
    }

    private sealed class Logger(CapturingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            owner.Lines.Enqueue(formatter(state, exception) + " " + exception);
    }
}

/// <summary>Jeton remplacé par des en-têtes (<c>sub</c>, rôles, <c>patient_id</c>, <c>establishments</c>).</summary>
public sealed class HeaderAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PaymentTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Roles", out var roles))
            claims.AddRange(roles.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(r => new Claim(ClaimTypes.Role, r)));
        if (Request.Headers.TryGetValue("X-Test-Patient", out var patient))
            claims.Add(new Claim("patient_id", patient.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Establishments", out var establishments))
            claims.Add(new Claim("establishments", establishments.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

/// <summary>Identité d'un appel : patient, professionnel dans un établissement, les deux, ou la plateforme.</summary>
public sealed record Caller(Guid? Patient = null, Guid? Establishment = null, string EstablishmentRole = "establishment_billing", bool Platform = false)
{
    public static Caller PatientOf(Guid patient) => new(Patient: patient);

    public static Caller Billing(Guid establishment) => new(Establishment: establishment);

    public static readonly Caller Admin = new(Platform: true);
}

public sealed class PaymentApiFactory(string adminConnectionString, TestClock clock, CapturingLoggerProvider logs)
    : ApiFactoryBase<Program, PaymentDbContext>(PostgreSqlFixture.ToAppConnectionString(adminConnectionString), string.Empty, string.Empty)
{
    public const string Secret = "integration-test-webhook-secret";

    protected override bool UseTestAuthentication => false;

    protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(adminConnectionString);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:PaymentSystem", PostgreSqlFixture.ToPaymentSystemConnectionString(adminConnectionString));
        builder.UseSetting("Payment:Webhook:Secret", Secret);
        // Le rattrapage est piloté par les tests ; les notifications sont envoyées par les tests.
        builder.UseSetting("Payment:Maintenance:Enabled", "false");
        builder.UseSetting("Payment:Simulator:NotificationUrl", string.Empty);
        builder.ConfigureLogging(logging => logging.AddProvider(logs).SetMinimumLevel(LogLevel.Information));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = HeaderAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = HeaderAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = HeaderAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = HeaderAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(HeaderAuthenticationHandler.SchemeName, _ => { });
        });
    }
}

/// <summary>Base neuve, API démarrée et aides de test (événements, appels, notifications, tâches, SQL hors RLS).</summary>
public sealed class PaymentHost : IAsyncDisposable
{
    private PaymentHost(string admin, TestClock clock, CapturingLoggerProvider logs)
    {
        AdminConnectionString = admin;
        Clock = clock;
        Logs = logs;
        Factory = new PaymentApiFactory(admin, clock, logs);
        Client = Factory.CreateClient();
    }

    public string AdminConnectionString { get; }

    public TestClock Clock { get; }

    public CapturingLoggerProvider Logs { get; }

    public PaymentApiFactory Factory { get; }

    public HttpClient Client { get; }

    public static async Task<PaymentHost> StartAsync(PostgreSqlFixture postgres) =>
        new(await postgres.CreatePaymentDatabaseAsync("payment_it"), new TestClock(), new CapturingLoggerProvider());

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }

    public async Task ConsumeAsync<TEvent>(TEvent integrationEvent) where TEvent : IntegrationEvent
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<TEvent>>().HandleAsync(integrationEvent);
    }

    /// <summary>Annonce un rendez-vous à payer ; rend son identifiant.</summary>
    public async Task<Guid> RequestPaymentAsync(Guid establishment, Guid patient, int amount = 10_000, int holdMinutes = 15, Guid? bookedBy = null)
    {
        var appointment = Guid.NewGuid();
        await ConsumeAsync(new AppointmentPaymentRequestedIntegrationEvent
        {
            EstablishmentId = establishment,
            AppointmentId = appointment,
            Code = "RDV-" + appointment.ToString("N")[..8].ToUpperInvariant(),
            PatientId = patient,
            BookedByPatientId = bookedBy ?? patient,
            AmountXof = amount,
            ExpiresAt = Clock.UtcNow.AddMinutes(holdMinutes)
        });
        return appointment;
    }

    /// <summary>Annonce la confirmation d'un rendez-vous, comme Appointment après <c>payment.succeeded</c>.</summary>
    public Task BookedAsync(Guid establishment, Guid appointment, Guid patient, string paymentMode = "online") =>
        ConsumeAsync(new AppointmentBookedIntegrationEvent
        {
            EstablishmentId = establishment,
            AppointmentId = appointment,
            Code = "RDV-BOOKED",
            PatientId = patient,
            BookedByPatientId = patient,
            PaymentMode = paymentMode,
            AmountXof = 10_000
        });

    public Task CancelAsync(Guid establishment, Guid appointment, Guid patient, bool refundEligible = true) =>
        ConsumeAsync(new AppointmentCancelledV2IntegrationEvent
        {
            EstablishmentId = establishment,
            AppointmentId = appointment,
            Code = "RDV-CANCEL",
            PatientId = patient,
            BookedByPatientId = patient,
            CancelledBy = "patient",
            RefundEligible = refundEligible
        });

    public async Task<HttpResponseMessage> SendAsync(Caller? caller, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (caller is not null)
        {
            var roles = new List<string>();
            if (caller.Patient is { } patient)
            {
                roles.Add("patient");
                request.Headers.Add("X-Test-Patient", patient.ToString());
            }

            if (caller.Establishment is { } establishment)
            {
                roles.Add("professional");
                request.Headers.Add("X-Test-Establishments", $"[{{\"id\":\"{establishment}\",\"roles\":[\"{caller.EstablishmentRole}\"]}}]");
                request.Headers.Add("X-Establishment-Id", establishment.ToString());
            }

            if (caller.Platform)
                roles.Add("platform_admin");
            request.Headers.Add("X-Test-Sub", "kc-" + (caller.Patient ?? caller.Establishment ?? Guid.Empty));
            request.Headers.Add("X-Test-Roles", string.Join(',', roles));
        }

        if (method == HttpMethod.Post)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }

    public Task<HttpResponseMessage> PayAsync(Guid patient, Guid appointment, string channel = "orange", string? phone = "+2250700000010") =>
        SendAsync(Caller.PatientOf(patient), HttpMethod.Post, "/api/v1/payments", new { appointmentId = appointment, channel, payerPhone = phone });

    public async Task<JsonElement> ReadAsync(Caller caller, string url)
    {
        var response = await SendAsync(caller, HttpMethod.Get, url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<string?> CodeAsync(HttpResponseMessage response) => (await JsonAsync(response)).GetProperty("code").GetString();

    /// <summary>Envoie une notification signée comme le ferait le simulateur.</summary>
    public async Task<HttpResponseMessage> NotifyAsync(string providerReference, string secret = PaymentApiFactory.Secret)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { providerReference });
        var timestamp = Clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/webhooks/simulator") { Content = new ByteArrayContent(body) };
        request.Headers.Add(WebhookSignature.TimestampHeader, timestamp);
        request.Headers.Add(WebhookSignature.SignatureHeader, WebhookSignature.Compute(secret, timestamp, body));
        return await Client.SendAsync(request);
    }

    public async Task ReconcileAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPaymentReconciliation>().RunAsync();
    }

    public async Task FollowUpRefundsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRefundFollowUp>().RunAsync();
    }

    /// <summary>Lecture par le superutilisateur du conteneur (hors RLS) : vérifications seulement.</summary>
    public async Task<T> ScalarAsync<T>(string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        for (var i = 0; i < parameters.Length; i++)
            command.Parameters.AddWithValue("p" + i, parameters[i]);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public Task<long> OutboxCountAsync(string routingKey) => ScalarAsync<long>("SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = @p0", routingKey);
}
