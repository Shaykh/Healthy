using Healthy.Patient.Infrastructure.Identity;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests.Identity;

/// <summary>Simulateur mémoire de l'administration d'identité (développement et tests).</summary>
public sealed class SimulatorPatientIdentityAdminTests
{
    [Fact]
    public async Task Given_NewUser_When_SettingPatientIdThenPhone_Then_BothAreKept()
    {
        var admin = new SimulatorPatientIdentityAdmin();
        var patientId = Guid.NewGuid();

        await admin.SetPatientIdAsync("u1", patientId);
        await admin.ChangePhoneAsync("u1", "+2250700000001");

        admin.Get("u1").ShouldBe(new SimulatedPatientIdentity(patientId, "+2250700000001"));
    }

    [Fact]
    public async Task Given_NewUser_When_ChangingPhoneThenSettingPatientId_Then_BothAreKept()
    {
        var admin = new SimulatorPatientIdentityAdmin();
        var patientId = Guid.NewGuid();

        await admin.ChangePhoneAsync("u1", "+2250700000001");
        await admin.SetPatientIdAsync("u1", patientId);

        admin.Get("u1").ShouldBe(new SimulatedPatientIdentity(patientId, "+2250700000001"));
    }

    [Fact]
    public async Task Given_Logouts_When_Counting_Then_EachCallIsCounted()
    {
        var admin = new SimulatorPatientIdentityAdmin();

        await admin.LogoutAllSessionsAsync("u1");
        await admin.LogoutAllSessionsAsync("u1");

        admin.LogoutCount("u1").ShouldBe(2);
        admin.LogoutCount("other").ShouldBe(0);
    }

    [Fact]
    public async Task Given_User_When_Deleted_Then_StateIsRemovedAndFlagged()
    {
        var admin = new SimulatorPatientIdentityAdmin();
        await admin.ChangePhoneAsync("u1", "+2250700000001");

        await admin.DeleteUserAsync("u1");
        await admin.DeleteUserAsync("never-existed");

        admin.Get("u1").ShouldBeNull();
        admin.IsDeleted("u1").ShouldBeTrue();
        admin.IsDeleted("u2").ShouldBeFalse();
    }
}
