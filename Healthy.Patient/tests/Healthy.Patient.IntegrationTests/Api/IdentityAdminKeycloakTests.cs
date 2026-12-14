using System.Net.Http.Json;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Infrastructure.Identity;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// CT-13-019 : l'adaptateur HTTP de Patient (client <c>healthy-patient-admin</c>) contre le Keycloak réel du dépôt, realm <c>patients</c> importé : attribut <c>patient_id</c>,
/// changement du nom d'utilisateur (numéro), fermeture des sessions, suppression, rejeu idempotent et indisponibilité du serveur.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class IdentityAdminKeycloakTests(PatientKeycloakFixture keycloak) : IClassFixture<PatientKeycloakFixture>
{
    private static int _counter = 900;

    private static string NextPhone() => "+22505" + Interlocked.Increment(ref _counter).ToString("D8");

    private static KeycloakPatientIdentityAdmin Create(string baseUrl, string secret = PatientKeycloakFixture.AdminClientSecret) =>
        new(new HttpClient(), Options.Create(new KeycloakAdminOptions { BaseUrl = baseUrl, Realm = PatientKeycloakFixture.Realm, ClientId = PatientKeycloakFixture.AdminClientId, ClientSecret = secret }), TimeProvider.System, NullLogger<KeycloakPatientIdentityAdmin>.Instance);

    [Fact]
    public async Task Given_RealKeycloak_When_Synchronising_Then_PatientIdPhoneSessionsAndDeletionFollowAndReplayIsHarmless()
    {
        var phone = NextPhone();
        var userId = await keycloak.CreateUserAsync(phone);
        var admin = Create(keycloak.BaseUrl);
        var patientId = Guid.NewGuid();

        await admin.SetPatientIdAsync(userId, patientId);
        await admin.SetPatientIdAsync(userId, patientId);
        var user = (await keycloak.ReadUserAsync(userId))!;
        user.Attributes["patient_id"].ShouldBe(patientId.ToString());
        user.Attributes["phone_number"].ShouldBe(phone, "the other attributes must survive the update");

        var newPhone = NextPhone();
        await admin.ChangePhoneAsync(userId, newPhone);
        await admin.ChangePhoneAsync(userId, newPhone);
        user = (await keycloak.ReadUserAsync(userId))!;
        user.Username.ShouldBe(newPhone);
        user.Attributes["phone_number"].ShouldBe(newPhone);
        user.Attributes["patient_id"].ShouldBe(patientId.ToString());

        await admin.LogoutAllSessionsAsync(userId);
        (await keycloak.ReadUserAsync(userId))!.SessionCount.ShouldBe(0);

        await admin.DeleteUserAsync(userId);
        (await keycloak.ReadUserAsync(userId)).ShouldBeNull();
        await admin.DeleteUserAsync(userId);

        await Should.ThrowAsync<IdentityAdminException>(() => admin.SetPatientIdAsync(Guid.NewGuid().ToString(), patientId));
    }

    [Fact]
    public async Task Given_PhoneOfAnotherAccount_When_ChangingThePhone_Then_TheAdapterFails()
    {
        var firstPhone = NextPhone();
        var secondPhone = NextPhone();
        var first = await keycloak.CreateUserAsync(firstPhone);
        await keycloak.CreateUserAsync(secondPhone);

        await Should.ThrowAsync<IdentityAdminException>(() => Create(keycloak.BaseUrl).ChangePhoneAsync(first, secondPhone));
    }

    [Fact]
    public async Task Given_UnreachableServerOrWrongSecret_When_Synchronising_Then_AnIdentityAdminExceptionIsRaisedWithoutLeakingTheSecret()
    {
        var userId = await keycloak.CreateUserAsync(NextPhone());

        var down = await Should.ThrowAsync<IdentityAdminException>(() => Create("http://127.0.0.1:1", "very-secret-value").SetPatientIdAsync(userId, Guid.NewGuid()));
        down.ToString().ShouldNotContain("very-secret-value");

        var wrong = await Should.ThrowAsync<IdentityAdminException>(() => Create(keycloak.BaseUrl, "wrong-secret-xyz").LogoutAllSessionsAsync(userId));
        wrong.ToString().ShouldNotContain("wrong-secret-xyz");
    }
}
