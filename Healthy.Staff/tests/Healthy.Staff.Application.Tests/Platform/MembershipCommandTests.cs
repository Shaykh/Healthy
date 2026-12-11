using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Commands.AcceptInvitation;
using Healthy.Staff.Application.Commands.InviteMember;
using Healthy.Staff.Application.Commands.RevokeMembership;
using Healthy.Staff.Application.Commands.UpdateMemberRoles;
using Healthy.Staff.Application.Queries.GetInvitation;
using Healthy.Staff.Domain;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Invitations, acceptation, rôles et retrait de membres (US-010 ; RG-011, RG-017 ; D8).</summary>
public sealed class MembershipCommandTests
{
    private readonly PlatformFakes _fakes = new();

    private InviteMemberCommandHandler InviteHandler() =>
        new(_fakes.Memberships.Object, _fakes.Professionals.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.User.Object, _fakes.Links.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    [Fact]
    public async Task Given_SecretaryInvitation_When_Inviting_Then_InvitedEventCarriesTheLinkAndMembershipChangedIsPublished()
    {
        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("Secretaire@Example.org", ["secretary"]), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("invited");
        result.Value.ProfessionalEmail.ShouldBe("secretaire@example.org");
        result.Value.ExpiresAt.ShouldBe(PlatformFakes.Now.AddDays(7));
        var invited = PlatformFakes.Events<MemberInvitedIntegrationEvent>(_fakes.Enqueued, "staff.member-invited").Single();
        invited.Email.ShouldBe("secretaire@example.org");
        invited.InvitationLink.ShouldStartWith("https://pro.example.org/invitation/" + PlatformFakes.Establishment.ToString("N") + ".");
        invited.EstablishmentId.ShouldBe(PlatformFakes.Establishment);
        PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Single().Status.ShouldBe("invited");
        _fakes.Memberships.Verify(m => m.AddAsync(It.Is<Membership>(x => x.TokenHash != null && x.TokenHash.Length == 64), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.Memberships.Verify(m => m.SyncLinkAsync(It.IsAny<Membership>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PractitionerRoleForUnknownEmail_When_Inviting_Then_Refused()
    {
        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("new@example.org", ["practitioner"]), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.practitioner_requires_verification");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PractitionerRoleForVerifiedProfessional_When_Inviting_Then_MembershipCarriesHisIdentifier()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.FindByEmailAsync("dr.kouassi@example.org", It.IsAny<CancellationToken>())).ReturnsAsync([professional]);

        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("dr.kouassi@example.org", ["practitioner"]), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ProfessionalId.ShouldBe(professional.Id);
    }

    [Fact]
    public async Task Given_AlreadyInvitedEmail_When_Inviting_Then_Conflict()
    {
        var existing = Membership.Invite(PlatformFakes.Establishment, "dup@example.org", ["secretary"], null, false, "h", "kc", PlatformFakes.Now).Value;
        _fakes.Memberships.Setup(m => m.FindOpenByEmailAsync("dup@example.org", It.IsAny<CancellationToken>())).ReturnsAsync([existing]);

        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("dup@example.org", ["reception"]), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.already_member");
    }

    [Fact]
    public async Task Given_NoActiveEstablishment_When_Inviting_Then_OutOfScope()
    {
        _fakes.Context.SetupGet(c => c.EstablishmentId).Returns((Guid?)null);

        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("a@b.ci", ["secretary"]), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_InvalidEmail_When_Inviting_Then_Refused()
    {
        var result = await InviteHandler().HandleAsync(new InviteMemberCommand("not-an-email", ["secretary"]), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.invalid_email");
    }

    private static Membership InvitationFor(string email, params string[] roles) =>
        Membership.Invite(PlatformFakes.Establishment, email, roles, null, false, InvitationToken.HashSecret("secret-1"), "kc-admin", PlatformFakes.Now.AddHours(-1)).Value;

    private AcceptInvitationCommandHandler AcceptHandler() =>
        new(_fakes.Memberships.Object, _fakes.Professionals.Object, _fakes.User.Object, _fakes.ContextAccessor.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private static string Token => $"{PlatformFakes.Establishment:N}.secret-1";

    private void StoredInvitation(Membership invitation) =>
        _fakes.Memberships.Setup(m => m.GetByTokenHashAsync(InvitationToken.HashSecret("secret-1"), It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

    [Fact]
    public async Task Given_RightAccount_When_Accepting_Then_MembershipIsActiveAndContextIsTheInvitationEstablishment()
    {
        var invitation = InvitationFor("dr.kouassi@example.org", "secretary");
        StoredInvitation(invitation);
        var professional = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("active");
        result.Value.ProfessionalId.ShouldBe(professional.Id);
        _fakes.ContextsUsed.ShouldBe([PlatformFakes.Establishment]);
        var changed = PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Single();
        (changed.Status, changed.ProfessionalId).ShouldBe(("active", professional.Id));
        _fakes.Memberships.Verify(m => m.SyncLinkAsync(invitation, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_AnotherAccountEmail_When_Accepting_Then_NotFound()
    {
        StoredInvitation(InvitationFor("someone.else@example.org", "secretary"));

        var result = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        result.Error.Code.ShouldBe("staff.invitation_not_found");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UnknownOrMalformedToken_When_Accepting_Then_NotFoundWithoutTouchingTheDatabaseForAMalformedToken()
    {
        var malformed = await AcceptHandler().HandleAsync(new AcceptInvitationCommand("garbage"), CancellationToken.None);
        var unknown = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        malformed.Error.Code.ShouldBe("staff.invitation_not_found");
        unknown.Error.Code.ShouldBe("staff.invitation_not_found");
        _fakes.Memberships.Verify(m => m.GetByTokenHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_InvitationOlderThanSevenDays_When_Accepting_Then_InvitationExpired()
    {
        var old = Membership.Invite(PlatformFakes.Establishment, "dr.kouassi@example.org", ["secretary"], null, false, InvitationToken.HashSecret("secret-1"), "kc", PlatformFakes.Now.AddDays(-8)).Value;
        StoredInvitation(old);
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(PlatformFakes.DraftProfessional());

        var result = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.invitation_expired");
    }

    [Fact]
    public async Task Given_AccountWithoutProfile_When_Accepting_Then_MinimalProfileIsCreatedWithTheTokenEmail()
    {
        StoredInvitation(InvitationFor("dr.kouassi@example.org", "reception"));
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        var result = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _fakes.Professionals.Verify(p => p.AddAsync(It.Is<Professional>(x => x.Email == "dr.kouassi@example.org" && x.RegisteredAt == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PractitionerInvitationAndUnverifiedAccount_When_Accepting_Then_Refused()
    {
        var invitation = Membership.Invite(PlatformFakes.Establishment, "dr.kouassi@example.org", ["practitioner"], Guid.NewGuid(), true, InvitationToken.HashSecret("secret-1"), "kc", PlatformFakes.Now).Value;
        StoredInvitation(invitation);
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(PlatformFakes.DraftProfessional());

        var result = await AcceptHandler().HandleAsync(new AcceptInvitationCommand(Token), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.practitioner_requires_verification");
    }

    [Fact]
    public async Task Given_RightAccount_When_ReadingInvitation_Then_ExpiredStatusIsComputed()
    {
        var old = Membership.Invite(PlatformFakes.Establishment, "dr.kouassi@example.org", ["secretary"], null, false, InvitationToken.HashSecret("secret-1"), "kc", PlatformFakes.Now.AddDays(-8)).Value;
        StoredInvitation(old);

        var result = await new GetInvitationQueryHandler(_fakes.Memberships.Object, _fakes.User.Object, _fakes.ContextAccessor.Object, _fakes.Time)
            .HandleAsync(new GetInvitationQuery(Token), CancellationToken.None);

        result.Value.Status.ShouldBe("expired");
    }

    [Fact]
    public async Task Given_AnotherAccountEmail_When_ReadingInvitation_Then_NotFound()
    {
        StoredInvitation(InvitationFor("someone.else@example.org", "secretary"));

        var result = await new GetInvitationQueryHandler(_fakes.Memberships.Object, _fakes.User.Object, _fakes.ContextAccessor.Object, _fakes.Time)
            .HandleAsync(new GetInvitationQuery(Token), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    private UpdateMemberRolesCommandHandler RolesHandler() =>
        new(_fakes.Memberships.Object, _fakes.Professionals.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private RevokeMembershipCommandHandler RevokeHandler() =>
        new(_fakes.Memberships.Object, _fakes.Guard.Object, _fakes.Context.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private Membership ActiveAdmin()
    {
        var admin = Membership.CreateActive(PlatformFakes.Establishment, Guid.NewGuid(), "admin@example.org", ["establishment_admin"], false, PlatformFakes.Now);
        _fakes.Memberships.Setup(m => m.GetAsync(admin.Id, It.IsAny<CancellationToken>())).ReturnsAsync(admin);
        return admin;
    }

    [Fact]
    public async Task Given_LastAdmin_When_RolesLoseAdmin_Then_LastEstablishmentAdmin()
    {
        var admin = ActiveAdmin();
        _fakes.Memberships.Setup(m => m.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await RolesHandler().HandleAsync(new UpdateMemberRolesCommand(admin.Id, ["secretary"]), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.last_establishment_admin");
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoAdmins_When_RolesChange_Then_MembershipChangedIsPublished()
    {
        var admin = ActiveAdmin();
        _fakes.Memberships.Setup(m => m.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var result = await RolesHandler().HandleAsync(new UpdateMemberRolesCommand(admin.Id, ["secretary"]), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Single().Roles.ShouldBe(["secretary"]);
    }

    [Fact]
    public async Task Given_PractitionerAddedToUnverifiedMember_When_RolesChange_Then_Refused()
    {
        var professional = PlatformFakes.DraftProfessional();
        var member = Membership.CreateActive(PlatformFakes.Establishment, professional.Id, "x@example.org", ["secretary"], false, PlatformFakes.Now);
        _fakes.Memberships.Setup(m => m.GetAsync(member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        _fakes.Professionals.Setup(p => p.GetAsync(professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        var result = await RolesHandler().HandleAsync(new UpdateMemberRolesCommand(member.Id, ["secretary", "practitioner"]), CancellationToken.None);

        result.Error.Code.ShouldBe("staff.practitioner_requires_verification");
    }

    [Fact]
    public async Task Given_MembershipOfAnotherEstablishment_When_ChangingRoles_Then_NotFound()
    {
        _fakes.Memberships.Setup(m => m.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Membership?)null);

        var result = await RolesHandler().HandleAsync(new UpdateMemberRolesCommand(Guid.NewGuid(), ["secretary"]), CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_LastAdmin_When_Revoked_Then_LastEstablishmentAdmin()
    {
        var admin = ActiveAdmin();
        _fakes.Memberships.Setup(m => m.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        (await RevokeHandler().HandleAsync(new RevokeMembershipCommand(admin.Id), CancellationToken.None)).Error.Code.ShouldBe("staff.last_establishment_admin");
    }

    [Fact]
    public async Task Given_Secretary_When_Revoked_Then_RevokedEventIsPublishedAndLinkIsSynced()
    {
        var member = Membership.CreateActive(PlatformFakes.Establishment, Guid.NewGuid(), "x@example.org", ["secretary"], false, PlatformFakes.Now);
        _fakes.Memberships.Setup(m => m.GetAsync(member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        _fakes.Memberships.Setup(m => m.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await RevokeHandler().HandleAsync(new RevokeMembershipCommand(member.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Single().Status.ShouldBe("revoked");
        _fakes.Memberships.Verify(m => m.SyncLinkAsync(member, It.IsAny<CancellationToken>()), Times.Once);
    }
}
