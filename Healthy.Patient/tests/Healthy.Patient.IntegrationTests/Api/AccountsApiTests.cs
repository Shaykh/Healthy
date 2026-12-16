using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Comptes patients de l'itération 13 de bout en bout sur PostgreSQL (API sous <c>healthy_app</c>, donc sous RLS) : premier appel, majorité, proches, responsables, support.
/// Les événements écrits dans l'outbox ne sont pas publiés (aucun courtier) : on les lit dans la table.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AccountsApiTests(PostgreSqlFixture postgres)
{
    private const string Me = "/api/v1/patients/me";
    private static int _counter = 100;

    private static string NextPhone() => "+22507" + Interlocked.Increment(ref _counter).ToString("D8");

    private static object Profile(string dateOfBirth = "1990-05-12") => new { firstName = "Awa", lastName = "Kone", dateOfBirth, gender = "female" };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> CodeAsync(HttpResponseMessage response) => (await JsonAsync(response)).GetProperty("code").GetString();

    private static async Task<TestCaller> RegisterAsync(AccountsApiHost host, string? phone = null)
    {
        var caller = TestCaller.NewPatient(phone ?? NextPhone());
        var response = await host.SendAsync(caller, HttpMethod.Put, Me, Profile());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return caller.WithId((await JsonAsync(response)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Given_FirstCall_When_UpdatingTheProfile_Then_ThePatientIsCreatedFromTheTokenAndRegisteredIsInTheOutbox()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var phone = NextPhone();
        var caller = TestCaller.NewPatient(phone);

        var response = await host.SendAsync(caller, HttpMethod.Put, Me, Profile());

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var body = await JsonAsync(response);
        body.GetProperty("phone").GetString().ShouldBe(phone);
        body.GetProperty("status").GetString().ShouldBe("active");
        body.GetProperty("missingFields").GetArrayLength().ShouldBe(0);
        var registered = await host.Database.OutboxPayloadsAsync("patient.registered");
        registered.ShouldHaveSingleItem().ShouldContain(caller.Subject);

        // Deuxième appel : mise à jour, pas de second événement d'inscription.
        var again = await host.SendAsync(caller.WithId(body.GetProperty("id").GetGuid()), HttpMethod.Put, Me, new { firstName = "Awa", lastName = "Traore", dateOfBirth = "1990-05-12", gender = "female" });
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.Database.OutboxPayloadsAsync("patient.registered")).Count.ShouldBe(1);
        (await host.Database.OutboxPayloadsAsync("patient.profile-updated")).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_UnderageAdult_When_CreatingTheOwnProfile_Then_400Underage()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var tooYoung = DateTime.UtcNow.AddYears(-10).ToString("yyyy-MM-dd");

        var response = await host.SendAsync(TestCaller.NewPatient(NextPhone()), HttpMethod.Put, Me, Profile(tooYoung));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CodeAsync(response)).ShouldBe("patient.underage");
        (await host.Database.OutboxPayloadsAsync("patient.registered")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoGuardiansAlready_When_AddingAThird_Then_409AndUnknownNumberIsIndistinguishableFromOutOfScope()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = await RegisterAsync(host);
        var second = await RegisterAsync(host);
        var third = await RegisterAsync(host);
        var stranger = await RegisterAsync(host);

        var child = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-5).ToString("yyyy-MM-dd"), gender = "male", relationship = "parent", legalRepresentative = true }, idempotent: true);
        child.StatusCode.ShouldBe(HttpStatusCode.Created, await child.Content.ReadAsStringAsync());
        var childId = (await JsonAsync(child)).GetProperty("id").GetGuid();
        (await host.Database.OutboxPayloadsAsync("patient.dependent-added")).Count.ShouldBe(1);

        var add = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = second.Phone, legalRepresentative = true }, idempotent: true);
        add.StatusCode.ShouldBe(HttpStatusCode.Created, await add.Content.ReadAsStringAsync());

        // Un numéro inconnu et une personne à charge hors portée donnent la même réponse (D3).
        var unknown = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = "+2250799999999", legalRepresentative = false }, idempotent: true);
        var otherChild = await host.SendAsync(stranger, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Fanta", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-3).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true }, idempotent: true);
        var otherChildId = (await JsonAsync(otherChild)).GetProperty("id").GetGuid();
        var outOfScope = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{otherChildId}/guardians", new { phone = third.Phone, legalRepresentative = false }, idempotent: true);

        // Limite atteinte : 2 responsables déjà liés.
        var limit = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = third.Phone, legalRepresentative = false }, idempotent: true);
        limit.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(limit)).ShouldBe("patient.guardian_limit_reached");

        outOfScope.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(outOfScope)).ShouldBe("access.out_of_scope");

        // Avec un seul responsable (autre enfant), le numéro inconnu répond exactement comme une personne hors portée.
        var singleGuardianChild = (await JsonAsync(await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Issa", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-2).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true }, idempotent: true))).GetProperty("id").GetGuid();
        var unknownSingle = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{singleGuardianChild}/guardians", new { phone = "+2250799999999", legalRepresentative = false }, idempotent: true);
        unknownSingle.StatusCode.ShouldBe(outOfScope.StatusCode);
        (await CodeAsync(unknownSingle)).ShouldBe(await CodeAsync(outOfScope));
        unknown.StatusCode.ShouldBe(HttpStatusCode.Conflict, "two guardians are already linked: the limit is checked before the phone lookup");
    }

    [Fact]
    public async Task Given_SoleLegalRepresentative_When_RemovingTheLinkOrDeletingTheAccount_Then_409UntilAnotherLegalRepresentativeExists()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = await RegisterAsync(host);
        var other = await RegisterAsync(host);
        var child = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-5).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true }, idempotent: true);
        var childId = (await JsonAsync(child)).GetProperty("id").GetGuid();

        var remove = await host.SendAsync(parent, HttpMethod.Delete, $"{Me}/dependents/{childId}");
        remove.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(remove)).ShouldBe("patient.last_legal_representative");

        var deletion = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/deletion-request");
        deletion.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(deletion)).ShouldBe("patient.deletion_blocked_by_dependent");

        (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = other.Phone, legalRepresentative = true }, idempotent: true))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        // B ne voit pas la personne à charge d'un autre responsable avant d'être lié, puis la voit : lecture sous RLS.
        (await host.SendAsync(parent, HttpMethod.Delete, $"{Me}/dependents/{childId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var list = await JsonAsync(await host.SendAsync(other, HttpMethod.Get, $"{Me}/dependents"));
        list.EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ShouldContain(childId);
        (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_404IndistinguishableFromUnknownAndNoLink()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = await RegisterAsync(host);
        var pending = await RegisterAsync(host);
        var child = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-5).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true }, idempotent: true);
        var childId = (await JsonAsync(child)).GetProperty("id").GetGuid();
        (await host.SendAsync(pending, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var refused = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = pending.Phone, legalRepresentative = true }, idempotent: true);
        var unknown = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = "+2250799999998", legalRepresentative = true }, idempotent: true);

        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CodeAsync(refused)).ShouldBe(await CodeAsync(unknown));
        (await host.Database.OutboxPayloadsAsync("patient.dependent-guardian-added")).ShouldBeEmpty();
        // Le seul représentant légal reste lié : il ne peut ni retirer son lien ni supprimer son compte.
        (await host.SendAsync(parent, HttpMethod.Delete, $"{Me}/dependents/{childId}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Given_OtherLegalRepresentativePendingDeletion_When_RemovingTheLinkOrDeletingTheAccount_Then_409LastLegalRepresentativeAndBlockedByDependent()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = await RegisterAsync(host);
        var other = await RegisterAsync(host);
        var child = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-5).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true }, idempotent: true);
        var childId = (await JsonAsync(child)).GetProperty("id").GetGuid();
        (await host.SendAsync(parent, HttpMethod.Post, $"{Me}/dependents/{childId}/guardians", new { phone = other.Phone, legalRepresentative = true }, idempotent: true))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        // B (actif, avec A comme autre représentant légal) demande sa suppression : admis.
        (await host.SendAsync(other, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var remove = await host.SendAsync(parent, HttpMethod.Delete, $"{Me}/dependents/{childId}");
        remove.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(remove)).ShouldBe("patient.last_legal_representative");
        var deletion = await host.SendAsync(parent, HttpMethod.Post, $"{Me}/deletion-request");
        deletion.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(deletion)).ShouldBe("patient.deletion_blocked_by_dependent");
        (await host.Database.OutboxPayloadsAsync("patient.dependent-removed")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Support_When_SearchingViewingAndChangingThePhone_Then_PhoneIsMaskedConflictIsRefusedAndAuditEventsAreInTheOutbox()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var other = await RegisterAsync(host);
        var id = patient.PatientId!.Value;

        var search = await host.SendAsync(TestCaller.Support, HttpMethod.Get, $"/api/v1/support/accounts?phone={Uri.EscapeDataString(patient.Phone!)}");
        search.StatusCode.ShouldBe(HttpStatusCode.OK, await search.Content.ReadAsStringAsync());
        var page = await JsonAsync(search);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var masked = page.GetProperty("items")[0].GetProperty("phoneMasked").GetString()!;
        masked.ShouldEndWith(patient.Phone![^2..]);
        masked.ShouldNotBe(patient.Phone);
        masked.ShouldNotContain(patient.Phone[4..^2]);
        (await host.Database.OutboxPayloadsAsync("patient.admin-action-recorded")).ShouldHaveSingleItem().ShouldContain("support-view");

        (await host.SendAsync(TestCaller.Support, HttpMethod.Get, $"/api/v1/support/accounts/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var conflict = await host.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{id}/phone", new { newPhone = other.Phone, identityCheck = "CNI vérifiée" });
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(conflict)).ShouldBe("patient.phone_already_used");

        var freePhone = NextPhone();
        var change = await host.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{id}/phone", new { newPhone = freePhone, identityCheck = "CNI vérifiée" });
        change.StatusCode.ShouldBe(HttpStatusCode.OK, await change.Content.ReadAsStringAsync());
        (await host.Database.OutboxPayloadsAsync("patient.phone-changed")).ShouldHaveSingleItem().ShouldContain(freePhone[1..]);
        (await host.Database.OutboxPayloadsAsync("patient.admin-action-recorded")).ShouldContain(p => p.Contains("support-change-phone"));

        // Un patient n'a pas accès au support (POL-193).
        (await host.SendAsync(patient, HttpMethod.Get, $"/api/v1/support/accounts/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_PhoneOfAnAccountPendingDeletion_When_SupportAssignsIt_Then_Conflict409()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var leaving = await RegisterAsync(host);
        (await host.SendAsync(leaving, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Le compte en attente de suppression occupe encore son numéro (REV-13-005) : la réattribution est refusée.
        var conflict = await host.SendAsync(TestCaller.Support, HttpMethod.Post, $"/api/v1/support/accounts/{patient.PatientId}/phone", new { newPhone = leaving.Phone, identityCheck = "CNI vérifiée" });

        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict, await conflict.Content.ReadAsStringAsync());
        (await CodeAsync(conflict)).ShouldBe("patient.phone_already_used");
        (await host.Database.OutboxPayloadsAsync("patient.phone-changed")).ShouldBeEmpty();
    }
}
