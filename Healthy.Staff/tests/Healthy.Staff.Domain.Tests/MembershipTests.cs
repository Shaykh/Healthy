using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Staff.Domain.Tests;

/// <summary>Appartenances : RG-011 (praticien vérifié), RG-016 (créateur), RG-017 (invitation de 7 jours, dernier administrateur).</summary>
public sealed class MembershipTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Establishment = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static Membership Invitation(params string[] roles) =>
        Membership.Invite(Establishment, "Invite@Example.org", roles.Length == 0 ? ["secretary"] : roles, null, false, "hash", "kc-admin", Now).Value;

    [Fact]
    public void Given_SecretaryInvitation_When_Created_Then_ItExpiresInSevenDaysAndEmailIsNormalised()
    {
        var membership = Invitation("secretary");

        membership.Status.ShouldBe(MembershipStatus.Invited);
        membership.ExpiresAt.ShouldBe(Now.AddDays(7));
        membership.Email.ShouldBe("invite@example.org");
        membership.EstablishmentId.ShouldBe(Establishment);
        membership.ProfessionalId.ShouldBeNull();
    }

    [Fact]
    public void Given_PractitionerRoleForUnverifiedProfessional_When_Invited_Then_Refused()
    {
        var result = Membership.Invite(Establishment, "a@b.ci", ["practitioner"], null, false, "hash", "kc", Now);

        result.Error.Code.ShouldBe("staff.practitioner_requires_verification");
    }

    [Fact]
    public void Given_PractitionerRoleForVerifiedProfessional_When_Invited_Then_Accepted() =>
        Membership.Invite(Establishment, "a@b.ci", ["practitioner", "secretary"], Guid.NewGuid(), true, "hash", "kc", Now).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_ActivePractitioner_When_Reading_Then_IsActivePractitioner() =>
        Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["practitioner"], false, Now).IsActivePractitioner.ShouldBeTrue();

    [Fact]
    public void Given_ActiveSecretaryOrInvitedPractitioner_When_Reading_Then_NotAnActivePractitioner()
    {
        Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["secretary"], false, Now).IsActivePractitioner.ShouldBeFalse();
        Membership.Invite(Establishment, "a@b.ci", ["practitioner"], Guid.NewGuid(), true, "hash", "kc", Now).Value.IsActivePractitioner.ShouldBeFalse();
    }

    [Theory]
    [InlineData("doctor")]
    [InlineData("platform_admin")]
    public void Given_UnknownRole_When_Invited_Then_Refused(string role) =>
        Membership.Invite(Establishment, "a@b.ci", [role], null, true, "hash", "kc", Now).Error.Code.ShouldBe("staff.invalid_roles");

    [Fact]
    public void Given_NoRole_When_Invited_Then_Refused() =>
        Membership.Invite(Establishment, "a@b.ci", [], null, true, "hash", "kc", Now).Error.Code.ShouldBe("staff.invalid_roles");

    [Fact]
    public void Given_Invitation_When_AcceptedBeforeExpiry_Then_MembershipIsActiveForTheProfessional()
    {
        var membership = Invitation("secretary");
        var professionalId = Guid.NewGuid();

        membership.Accept(professionalId, false, Now.AddDays(6)).IsSuccess.ShouldBeTrue();

        membership.Status.ShouldBe(MembershipStatus.Active);
        membership.ProfessionalId.ShouldBe(professionalId);
    }

    [Fact]
    public void Given_Invitation_When_AcceptedAfterSevenDays_Then_ItIsExpired()
    {
        var membership = Invitation("secretary");

        var result = membership.Accept(Guid.NewGuid(), false, Now.AddDays(7).AddSeconds(1));

        result.Error.Code.ShouldBe("staff.invitation_expired");
        membership.Status.ShouldBe(MembershipStatus.Invited);
        membership.EffectiveStatus(Now.AddDays(8)).ShouldBe(MembershipStatus.Expired);
    }

    [Fact]
    public void Given_PractitionerInvitation_When_AcceptedByUnverifiedProfessional_Then_Refused()
    {
        var membership = Membership.Invite(Establishment, "a@b.ci", ["practitioner"], Guid.NewGuid(), true, "hash", "kc", Now).Value;

        membership.Accept(Guid.NewGuid(), false, Now).Error.Code.ShouldBe("staff.practitioner_requires_verification");
    }

    [Fact]
    public void Given_ActiveMembership_When_AcceptedAgain_Then_ItIsRefused()
    {
        var membership = Invitation("secretary");
        membership.Accept(Guid.NewGuid(), false, Now);

        membership.Accept(Guid.NewGuid(), false, Now).Error.Code.ShouldBe("staff.invitation_not_pending");
    }

    [Fact]
    public void Given_CreatorOfAPractice_When_CreatedUnverified_Then_PractitionerIsGrantedAtVerification()
    {
        var membership = Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["establishment_admin"], pendingPractitionerGrant: true, Now);

        membership.IsActiveAdmin.ShouldBeTrue();
        membership.PendingPractitionerGrant.ShouldBeTrue();
        membership.GrantPractitionerIfPending().ShouldBeTrue();
        membership.Roles.ShouldBe(["establishment_admin", "practitioner"]);
        membership.PendingPractitionerGrant.ShouldBeFalse();
        membership.GrantPractitionerIfPending().ShouldBeFalse();
    }

    [Fact]
    public void Given_LastActiveAdmin_When_RolesLoseAdmin_Then_Refused()
    {
        var membership = Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["establishment_admin"], false, Now);

        var result = membership.ChangeRoles(["secretary"], false, isLastActiveAdmin: true);

        result.Error.Code.ShouldBe("staff.last_establishment_admin");
        membership.Roles.ShouldBe(["establishment_admin"]);
    }

    [Fact]
    public void Given_AnotherAdminExists_When_RolesLoseAdmin_Then_Accepted()
    {
        var membership = Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["establishment_admin"], false, Now);

        membership.ChangeRoles(["secretary"], false, isLastActiveAdmin: false).IsSuccess.ShouldBeTrue();

        membership.Roles.ShouldBe(["secretary"]);
    }

    [Fact]
    public void Given_ActiveMembership_When_PractitionerAddedForUnverified_Then_Refused()
    {
        var membership = Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["secretary"], false, Now);

        membership.ChangeRoles(["secretary", "practitioner"], false, false).Error.Code.ShouldBe("staff.practitioner_requires_verification");
    }

    [Fact]
    public void Given_LastActiveAdmin_When_Revoked_Then_Refused()
    {
        var membership = Membership.CreateActive(Establishment, Guid.NewGuid(), "a@b.ci", ["establishment_admin"], false, Now);

        membership.Revoke(isLastActiveAdmin: true).Error.Code.ShouldBe("staff.last_establishment_admin");
    }

    [Fact]
    public void Given_PendingInvitationOfAnAdmin_When_Revoked_Then_ItIsCancelledWithoutRg017Check()
    {
        var membership = Invitation("establishment_admin");

        membership.Revoke(isLastActiveAdmin: true).IsSuccess.ShouldBeTrue();

        membership.Status.ShouldBe(MembershipStatus.Revoked);
    }

    [Fact]
    public void Given_RevokedMembership_When_Revoked_Then_TransitionIsRefused()
    {
        var membership = Invitation("secretary");
        membership.Revoke(false);

        membership.Revoke(false).Error.Code.ShouldBe("staff.invalid_transition");
    }
}
