using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Application.Identity;
using Healthy.Staff.Application.IntegrationEvents;
using Healthy.Staff.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Synchronisation des claims Keycloak (D7, CT-12-021) : l'attribut est recalculé en entier depuis les appartenances actives du professionnel.</summary>
public sealed class IdentitySyncTests
{
    private static readonly Guid EstablishmentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EstablishmentB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid EstablishmentC = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private readonly PlatformFakes _fakes = new();
    private readonly Mock<IProfessionalIdentityAdmin> _identity = new();
    private readonly List<IReadOnlyList<IdentityEstablishment>> _establishments = [];
    private readonly List<bool> _mfa = [];
    private readonly List<Guid> _professionalIds = [];
    private readonly Professional _professional = PlatformFakes.VerifiedProfessional();

    public IdentitySyncTests()
    {
        _identity.Setup(i => i.SetProfessionalIdAsync("kc-user-1", It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Callback((string _, Guid id, CancellationToken _) => _professionalIds.Add(id)).Returns(Task.CompletedTask);
        _identity.Setup(i => i.SetEstablishmentsAsync("kc-user-1", It.IsAny<IReadOnlyList<IdentityEstablishment>>(), It.IsAny<CancellationToken>()))
            .Callback((string _, IReadOnlyList<IdentityEstablishment> list, CancellationToken _) => _establishments.Add(list)).Returns(Task.CompletedTask);
        _identity.Setup(i => i.SetMfaRequiredAsync("kc-user-1", It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback((string _, bool required, CancellationToken _) => _mfa.Add(required)).Returns(Task.CompletedTask);
        _fakes.Professionals.Setup(p => p.GetAsync(_professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_professional);
    }

    private ProfessionalIdentitySynchronizer Synchronizer() =>
        new(_fakes.Professionals.Object, _fakes.Memberships.Object, _identity.Object, _fakes.Time, NullLogger<ProfessionalIdentitySynchronizer>.Instance);

    private MembershipChangedIdentitySyncHandler MembershipHandler() => new(Synchronizer());

    private ProfessionalRegisteredIdentitySyncHandler RegisteredHandler() => new(Synchronizer());

    private MembershipLink Link(Guid establishment, params string[] roles) =>
        MembershipLink.From(Membership.CreateActive(establishment, _professional.Id, "dr@example.org", roles, false, PlatformFakes.Now));

    private MembershipLink Revoked(Guid establishment, params string[] roles)
    {
        var membership = Membership.CreateActive(establishment, _professional.Id, "dr@example.org", roles, false, PlatformFakes.Now);
        membership.Revoke(false).IsSuccess.ShouldBeTrue();
        return MembershipLink.From(membership);
    }

    private MembershipLink Invited(Guid establishment)
    {
        var membership = Membership.Invite(establishment, "dr@example.org", ["secretary"], _professional.Id, true, "hash", "kc-admin", PlatformFakes.Now).Value;
        return MembershipLink.From(membership);
    }

    private void GivenLinks(params MembershipLink[] links) =>
        _fakes.Memberships.Setup(m => m.GetLinksAsync(_professional.Id, It.IsAny<CancellationToken>())).ReturnsAsync(links);

    private MembershipChangedIntegrationEvent Changed(Guid? professionalId) =>
        new() { MembershipId = Guid.NewGuid(), ProfessionalId = professionalId, EstablishmentId = EstablishmentA, Status = "active", Roles = ["establishment_admin"] };

    [Fact]
    public async Task Given_ActiveRevokedAndInvitedMemberships_When_MembershipChanged_Then_OnlyActiveOnesAreWrittenWithTheirRoles()
    {
        GivenLinks(Link(EstablishmentB, "secretary", "practitioner"), Link(EstablishmentA, "establishment_admin"), Revoked(EstablishmentC, "secretary"), Invited(EstablishmentC));

        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        var written = _establishments.ShouldHaveSingleItem();
        written.Select(e => e.Id).ShouldBe([EstablishmentA, EstablishmentB]);
        written[0].Roles.ShouldBe(["establishment_admin"]);
        written[1].Roles.ShouldBe(["practitioner", "secretary"]);
        _professionalIds.ShouldBe([_professional.Id]);
    }

    [Fact]
    public async Task Given_RolesChangedInTheDatabase_When_MembershipChangedAgain_Then_TheWholeAttributeFollows()
    {
        GivenLinks(Link(EstablishmentA, "secretary"));
        await MembershipHandler().HandleAsync(Changed(_professional.Id));
        GivenLinks(Link(EstablishmentA, "establishment_admin", "secretary"));
        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        _establishments[0].Single().Roles.ShouldBe(["secretary"]);
        _establishments[1].Single().Roles.ShouldBe(["establishment_admin", "secretary"]);
    }

    [Fact]
    public async Task Given_AllMembershipsRevoked_When_MembershipChanged_Then_AttributeIsEmptyAndMfaRemoved()
    {
        GivenLinks(Revoked(EstablishmentA, "establishment_admin"));

        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        _establishments.ShouldHaveSingleItem().ShouldBeEmpty();
        _mfa.ShouldBe([false]);
    }

    [Fact]
    public async Task Given_ExpiredInvitation_When_MembershipChanged_Then_ItIsNotInTheAttribute()
    {
        var expired = Membership.Invite(EstablishmentA, "dr@example.org", ["secretary"], _professional.Id, true, "hash", "kc-admin", PlatformFakes.Now.AddDays(-30)).Value;
        GivenLinks(MembershipLink.From(expired));

        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        _establishments.ShouldHaveSingleItem().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ActiveAdmin_When_Synchronised_Then_MfaIsRequiredThenRemovedWhenTheRoleDisappears()
    {
        GivenLinks(Link(EstablishmentA, "establishment_admin"));
        await MembershipHandler().HandleAsync(Changed(_professional.Id));
        GivenLinks(Link(EstablishmentA, "secretary"));
        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        _mfa.ShouldBe([true, false]);
    }

    [Fact]
    public async Task Given_RegistrationAndMembershipMessages_When_HandledInEitherOrder_Then_TheFinalStateIsComplete()
    {
        GivenLinks(Link(EstablishmentA, "establishment_admin"), Link(EstablishmentB, "secretary"));
        var registered = new ProfessionalRegisteredIntegrationEvent { ProfessionalId = _professional.Id, Email = "dr@example.org", FirstName = "Aya", LastName = "Kouassi" };

        await RegisteredHandler().HandleAsync(registered);
        await MembershipHandler().HandleAsync(Changed(_professional.Id));
        var inOrder = (_professionalIds.Last(), _establishments.Last().Select(e => $"{e.Id}:{string.Join(",", e.Roles)}").ToList(), _mfa.Last());

        _professionalIds.Clear();
        _establishments.Clear();
        _mfa.Clear();
        await MembershipHandler().HandleAsync(Changed(_professional.Id));
        await RegisteredHandler().HandleAsync(registered);
        var reversed = (_professionalIds.Last(), _establishments.Last().Select(e => $"{e.Id}:{string.Join(",", e.Roles)}").ToList(), _mfa.Last());

        // Chaque message recalcule l'état complet depuis la base : le dernier écrit est juste, quel que soit l'ordre (D7).
        reversed.Item1.ShouldBe(_professional.Id);
        reversed.Item2.ShouldBe(inOrder.Item2);
        reversed.Item3.ShouldBeTrue();
        inOrder.Item3.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_TheSameMessageReplayed_When_Handled_Then_TheSameValuesAreWritten()
    {
        GivenLinks(Link(EstablishmentA, "establishment_admin"));

        await MembershipHandler().HandleAsync(Changed(_professional.Id));
        await MembershipHandler().HandleAsync(Changed(_professional.Id));

        _establishments.Select(list => list.Select(e => $"{e.Id}:{string.Join(",", e.Roles)}").ToList()).Distinct(new SequenceComparer()).Count().ShouldBe(1);
        _mfa.ShouldBe([true, true]);
    }

    [Fact]
    public async Task Given_InvitationNotYetAccepted_When_MembershipChanged_Then_NothingIsSynchronised()
    {
        await MembershipHandler().HandleAsync(Changed(null));

        _identity.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_UnknownProfessional_When_MembershipChanged_Then_PermanentFailure()
    {
        var unknown = Guid.NewGuid();
        _fakes.Professionals.Setup(p => p.GetAsync(unknown, It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => MembershipHandler().HandleAsync(Changed(unknown)));
    }

    [Fact]
    public async Task Given_RegisteredProfessional_When_ProfessionalRegistered_Then_ProfessionalIdIsSetAndTheAttributeComputed()
    {
        GivenLinks(Link(EstablishmentA, "establishment_admin"));

        await RegisteredHandler().HandleAsync(new ProfessionalRegisteredIntegrationEvent { ProfessionalId = _professional.Id, Email = "dr@example.org" });

        _professionalIds.ShouldBe([_professional.Id]);
        _establishments.ShouldHaveSingleItem().Single().Id.ShouldBe(EstablishmentA);
    }

    [Fact]
    public async Task Given_KeycloakUnavailable_When_MembershipChanged_Then_TheExceptionPropagatesForRetryAndDeadLetter()
    {
        GivenLinks(Link(EstablishmentA, "secretary"));
        _identity.Setup(i => i.SetProfessionalIdAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IdentityAdminException("Keycloak unavailable."));

        var error = await Should.ThrowAsync<IdentityAdminException>(() => MembershipHandler().HandleAsync(Changed(_professional.Id)));
        error.ShouldNotBeAssignableTo<PermanentIntegrationEventException>();
    }

    [Fact]
    public async Task Given_ShellProfessionalWithoutRegistrationEvent_When_MembershipChanged_Then_ProfessionalIdIsStillSet()
    {
        // Écart 5 de la Task 7 : le profil minimal créé par la création d'établissement ne publie pas d'inscription ; la synchronisation pose donc toujours professional_id.
        var shell = Professional.CreateShell("kc-user-1", null);
        _fakes.Professionals.Setup(p => p.GetAsync(shell.Id, It.IsAny<CancellationToken>())).ReturnsAsync(shell);
        _fakes.Memberships.Setup(m => m.GetLinksAsync(shell.Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await MembershipHandler().HandleAsync(Changed(shell.Id));

        _professionalIds.ShouldBe([shell.Id]);
    }
}

internal sealed class SequenceComparer : IEqualityComparer<List<string>>
{
    public bool Equals(List<string>? x, List<string>? y) => x!.SequenceEqual(y!);

    public int GetHashCode(List<string> obj) => string.Join("|", obj).GetHashCode();
}
