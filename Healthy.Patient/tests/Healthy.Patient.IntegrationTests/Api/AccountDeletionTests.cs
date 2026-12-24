using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.Application.IntegrationEvents;
using Healthy.Patient.Infrastructure.Identity;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Suppression de compte (D10, RG-007) sur PostgreSQL sous <c>healthy_app</c> : demande, annulation à la première requête après reconnexion, anonymisation à l'échéance
/// avec une horloge injectée, exécution unique avec deux instances (<c>FOR UPDATE SKIP LOCKED</c>), proches sans autre responsable, puis suppression du compte Keycloak (simulateur).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AccountDeletionTests(PostgreSqlFixture postgres)
{
    private const string Me = "/api/v1/patients/me";
    private static int _counter = 500;

    private static string NextPhone() => "+22507" + Interlocked.Increment(ref _counter).ToString("D8");

    private static async Task<TestCaller> RegisterAsync(AccountsApiHost host)
    {
        var caller = TestCaller.NewPatient(NextPhone());
        var response = await host.SendAsync(caller, HttpMethod.Put, Me, new { firstName = "Awa", lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return caller.WithId((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
    }

    private static AccountDeletionHostedService NewRunner(AccountsApiHost host) => new(
        host.Services.GetRequiredService<IServiceScopeFactory>(),
        host.Services.GetRequiredService<IEstablishmentContextAccessor>(),
        host.Clock,
        NullLogger<AccountDeletionHostedService>.Instance);

    private static async Task<string> StatusAsync(AccountsApiHost host, TestCaller caller)
    {
        var response = await host.SendAsync(caller, HttpMethod.Get, Me);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString()!;
    }

    [Fact]
    public async Task Given_DeletionRequested_When_TheSameTokenCallsAgain_Then_ItStaysPendingAndAReconnectionCancelsIt()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);

        var request = await host.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request");
        request.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await host.Database.OutboxPayloadsAsync("patient.deletion-requested")).Count.ShouldBe(1);
        (await request.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("effectiveAt").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow.AddDays(29));

        // Aucune annulation jusque-là : la date est absente ou nulle.
        var before = await (await host.SendAsync(patient, HttpMethod.Get, Me)).Content.ReadFromJsonAsync<JsonElement>();
        (!before.TryGetProperty("deletionCancelledAt", out var cancelledBefore) || cancelledBefore.ValueKind == JsonValueKind.Null).ShouldBeTrue();

        // Même jeton (émis avant la demande) : le compte reste en attente.
        (await host.SendAsync(patient.IssuedAt(DateTimeOffset.UtcNow.AddMinutes(-5)), HttpMethod.Get, Me)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await StatusAsync(host, patient.IssuedAt(DateTimeOffset.UtcNow.AddMinutes(-5)))).ShouldBe("deletion_pending");

        // Une seconde demande est refusée tant que la première est ouverte.
        (await host.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Reconnexion par OTP : jeton émis après la demande, la première requête annule.
        var reconnected = patient.IssuedAt(DateTimeOffset.UtcNow.AddSeconds(30));
        (await StatusAsync(host, reconnected)).ShouldBe("active");
        // D10 : la réponse porte la date d'annulation (bandeau « suppression annulée » côté client) ; elle persiste tant qu'une nouvelle demande ne l'a pas remplacée.
        var afterCancel = await (await host.SendAsync(reconnected, HttpMethod.Get, Me)).Content.ReadFromJsonAsync<JsonElement>();
        afterCancel.GetProperty("deletionCancelledAt").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
        (await host.Database.OutboxPayloadsAsync("patient.deletion-cancelled")).Count.ShouldBe(1);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"DeletionRequests\" WHERE \"CancelledAt\" IS NOT NULL")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_DueDeletion_When_TwoInstancesRunConcurrently_Then_TheAccountIsAnonymisedExactlyOnceAndKeycloakAccountIsDeleted()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        (await host.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Avant l'échéance : rien n'est supprimé.
        (await NewRunner(host).RunOnceAsync(default)).ShouldBe(0);
        (await StatusAsync(host, patient.IssuedAt(DateTimeOffset.UtcNow.AddMinutes(-5)))).ShouldBe("deletion_pending");

        host.Clock.Advance(TimeSpan.FromDays(31));
        var results = await Task.WhenAll(NewRunner(host).RunOnceAsync(default), NewRunner(host).RunOnceAsync(default));

        results.Sum().ShouldBe(1);
        (await host.Database.OutboxPayloadsAsync("patient.account-deleted")).Count.ShouldBe(1);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Patients\" WHERE \"Id\" = @id AND \"Status\" = 'Deleted' AND \"FirstName\" = 'Anonymised' AND \"PhoneNumber\" IS NULL AND \"KeycloakUserId\" IS NULL", ("id", patient.PatientId!.Value))).ShouldBe(1);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"DeletionRequests\" WHERE \"ExecutedAt\" IS NOT NULL AND \"KeycloakUserId\" IS NOT NULL")).ShouldBe(1);

        // Le consommateur de patient.account-deleted supprime le compte Keycloak (simulateur) puis efface le sujet conservé.
        var simulator = (SimulatorPatientIdentityAdmin)host.Services.GetRequiredService<Healthy.Patient.Application.Abstractions.IPatientIdentityAdmin>();
        using (var scope = host.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>>();
            await handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = patient.PatientId.Value });
            await handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = patient.PatientId.Value });
        }

        simulator.IsDeleted(patient.Subject).ShouldBeTrue();
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"DeletionRequests\" WHERE \"KeycloakUserId\" IS NOT NULL")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_DueDeletion_When_ADependentHasAnotherGuardian_Then_OnlyTheOrphanDependentIsAnonymised()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = await RegisterAsync(host);
        var coParent = await RegisterAsync(host);
        var alone = await RegisterAsync(host);
        object child(string name) => new { firstName = name, lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-6).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true };

        var shared = (await (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", child("Shared"), idempotent: true)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{shared}/guardians", new { phone = coParent.Phone, legalRepresentative = true }, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var orphan = (await (await host.SendAsync(alone, HttpMethod.Post, $"{Me}/dependents", child("Orphan"), idempotent: true)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // `alone` ne peut pas se supprimer tant qu'il est seul représentant légal ; il se délie de la personne à charge d'un autre est impossible : on force la situation à l'échéance
        // en insérant une demande déjà échue (le refus RG-007 ne vaut qu'à la demande), pour vérifier le traitement des proches.
        foreach (var due in new[] { alone.PatientId!.Value, parent.PatientId!.Value })
        {
            await host.Database.SeedDeletionRequestAsync(due, DateTime.UtcNow.AddDays(-1));
            await using var admin = await PatientDatabase.OpenAsync(host.Database.AdminConnectionString);
            await PatientDatabase.ExecuteAsync(admin, "UPDATE \"Patients\" SET \"Status\" = 'DeletionPending', \"DeletionRequestedAt\" = now() - interval '31 days', \"DeletionEffectiveAt\" = now() - interval '1 day' WHERE \"Id\" = @id", ("id", due));
        }

        host.Clock.Advance(TimeSpan.FromMinutes(1));

        (await NewRunner(host).RunOnceAsync(default)).ShouldBe(2);

        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Patients\" WHERE \"Id\" = @id AND \"Status\" = 'Deleted'", ("id", orphan))).ShouldBe(1);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Patients\" WHERE \"Id\" = @id AND \"Status\" = 'Deleted'", ("id", shared))).ShouldBe(0);
        // REV-16-009 : les événements publiés listent le seul proche anonymisé, jamais celui qui garde un responsable.
        var listed = (await host.Database.OutboxPayloadsAsync("patient.account-deleted"))
            .SelectMany(payload => System.Text.Json.JsonSerializer.Deserialize<PatientAccountDeletedIntegrationEvent>(payload, Healthy.Shared.IntegrationEvents.IntegrationEventJson.Options)!.AnonymisedDependentIds)
            .ToList();
        listed.ShouldBe([orphan]);
        // `shared` reste lié à son autre responsable.
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Dependencies\" WHERE \"DependentPatientId\" = @id AND \"GuardianPatientId\" = @g", ("id", shared), ("g", coParent.PatientId!.Value))).ShouldBe(1);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Dependencies\" WHERE \"GuardianPatientId\" = ANY(@g)", ("g", new[] { parent.PatientId.Value, alone.PatientId.Value }))).ShouldBe(0);
    }

    [Fact]
    public async Task Given_DeletionRequestedAndPhoneChanged_When_IdentityHandlersRun_Then_SessionsAreClosedAndThePhoneFollowsAndReplayIsHarmless()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var simulator = (SimulatorPatientIdentityAdmin)host.Services.GetRequiredService<Healthy.Patient.Application.Abstractions.IPatientIdentityAdmin>();
        using var scope = host.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var id = patient.PatientId!.Value;

        var registered = sp.GetRequiredService<IIntegrationEventHandler<PatientRegisteredIntegrationEvent>>();
        await registered.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = id, KeycloakUserId = patient.Subject });
        await registered.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = id, KeycloakUserId = patient.Subject });
        simulator.Get(patient.Subject)!.PatientId.ShouldBe(id);

        // Les consommateurs relisent l'état de la base (REV-13-002) : le numéro est changé par le support, la suppression demandée par le patient, puis les événements sont consommés.
        var newPhone = NextPhone();
        (await host.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{id}/phone", new { newPhone, identityCheck = "CNI vérifiée" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var phone = sp.GetRequiredService<IIntegrationEventHandler<PatientPhoneChangedIntegrationEvent>>();
        await phone.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = id, OldPhone = patient.Phone!, NewPhone = newPhone });
        simulator.Get(patient.Subject)!.Phone.ShouldBe(newPhone);
        simulator.LogoutCount(patient.Subject).ShouldBe(1);

        (await host.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        // Nouvelle portée : le contexte de la portée précédente a déjà chargé la fiche (statut actif) avant la demande de suppression.
        using var deletionScope = host.Services.CreateScope();
        await deletionScope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<PatientDeletionRequestedIntegrationEvent>>()
            .HandleAsync(new PatientDeletionRequestedIntegrationEvent { PatientId = id });
        simulator.LogoutCount(patient.Subject).ShouldBe(2);

        await Should.ThrowAsync<PermanentIntegrationEventException>(() =>
            phone.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = Guid.NewGuid(), NewPhone = newPhone }));
    }
}
