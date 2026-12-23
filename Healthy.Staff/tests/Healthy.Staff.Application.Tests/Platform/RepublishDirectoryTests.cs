using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Commands.RepublishDirectory;
using Healthy.Staff.Domain;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Commande d'exploitation <c>republish-directory</c> (REV-14-003) : l'état existant est republié par l'outbox pour alimenter l'annuaire.</summary>
public sealed class RepublishDirectoryTests
{
    private static readonly Guid EstablishmentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EstablishmentB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PlatformFakes _fakes = new();

    private RepublishDirectoryCommandHandler Handler() =>
        new(_fakes.Professionals.Object, _fakes.Memberships.Object, _fakes.Acts.Object, _fakes.ContextAccessor.Object, _fakes.Outbox, _fakes.UnitOfWork.Object);

    [Fact]
    public async Task Given_ExistingProfessionalsAndActs_When_Republishing_Then_OneEventPerProfessionalAndActIsInTheOutbox()
    {
        var first = PlatformFakes.VerifiedProfessional();
        var second = PlatformFakes.DraftProfessional(keycloakUserId: "kc-user-2");
        _fakes.Professionals.Setup(p => p.ListAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([first, second]);
        _fakes.Memberships.Setup(m => m.GetLinkedEstablishmentIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([EstablishmentA, EstablishmentB]);
        var actA = Act.Create(EstablishmentA, first.Id, "Consultation", 30, 15000, 0, true, true).Value;
        var actB = Act.Create(EstablishmentB, first.Id, "Suivi", 20, 10000, 0, false, true).Value;
        _fakes.ContextAccessor.Setup(c => c.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>())).Returns((Guid? id, Guid? _) =>
        {
            _fakes.ContextsUsed.Add(id);
            _fakes.Acts.Setup(a => a.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(id == EstablishmentA ? [actA] : [actB]);
            return Mock.Of<IDisposable>();
        });

        var result = await Handler().HandleAsync(new RepublishDirectoryCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.Professionals, result.Value.Acts).ShouldBe((2, 2));
        var profiles = PlatformFakes.Events<ProfessionalProfileChangedIntegrationEvent>(_fakes.Enqueued, "staff.professional-profile-changed");
        profiles.Select(p => p.ProfessionalId).ShouldBe([first.Id, second.Id], ignoreOrder: true);
        profiles.Single(p => p.ProfessionalId == first.Id).DisplayName.ShouldBe(first.DisplayName);
        var acts = PlatformFakes.Events<ActChangedIntegrationEvent>(_fakes.Enqueued, "staff.act-changed");
        acts.Select(a => a.ActId).ShouldBe([actA.Id, actB.Id], ignoreOrder: true);
        acts.ShouldAllBe(a => !a.Deleted);
        _fakes.ContextsUsed.Where(id => id is not null).ShouldBe([EstablishmentA, EstablishmentB], ignoreOrder: true);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    /// <summary>
    /// Recette de l'itération 15 : les appartenances antérieures au déploiement d'Appointment n'atteignaient jamais sa projection <c>EstablishmentPractitioners</c>
    /// (aucune plage possible) ; la commande republie donc aussi un <c>staff.membership-changed</c> par appartenance, dans le contexte de son établissement.
    /// </summary>
    [Fact]
    public async Task Given_ExistingMemberships_When_Republishing_Then_OneMembershipChangedPerMembershipIsInTheOutbox()
    {
        var practitioner = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.ListAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([practitioner]);
        _fakes.Memberships.Setup(m => m.GetLinkedEstablishmentIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([EstablishmentA, EstablishmentB]);
        var now = DateTime.UtcNow;
        var membershipA = Membership.CreateActive(EstablishmentA, practitioner.Id, "pro@example.test", ["practitioner"], false, now);
        var membershipB = Membership.CreateActive(EstablishmentB, practitioner.Id, "pro@example.test", ["practitioner", "establishment_admin"], false, now);
        _fakes.ContextAccessor.Setup(c => c.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>())).Returns((Guid? id, Guid? _) =>
        {
            _fakes.Acts.Setup(a => a.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
            _fakes.Memberships.Setup(m => m.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(id == EstablishmentA ? [membershipA] : [membershipB]);
            return Mock.Of<IDisposable>();
        });

        var result = await Handler().HandleAsync(new RepublishDirectoryCommand(), CancellationToken.None);

        result.Value.Memberships.ShouldBe(2);
        var events = PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed");
        events.Select(e => (e.MembershipId, e.EstablishmentId)).ShouldBe([(membershipA.Id, (Guid?)EstablishmentA), (membershipB.Id, (Guid?)EstablishmentB)], ignoreOrder: true);
        events.Single(e => e.MembershipId == membershipB.Id).Roles.ShouldBe(["practitioner", "establishment_admin"], ignoreOrder: true);
        events.ShouldAllBe(e => e.ProfessionalId == practitioner.Id);
    }

    [Fact]
    public async Task Given_NothingToRepublish_When_Republishing_Then_NothingIsEnqueued()
    {
        _fakes.Professionals.Setup(p => p.ListAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _fakes.Memberships.Setup(m => m.GetLinkedEstablishmentIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await Handler().HandleAsync(new RepublishDirectoryCommand(), CancellationToken.None);

        (result.Value.Professionals, result.Value.Acts).ShouldBe((0, 0));
        _fakes.Enqueued.ShouldBeEmpty();
    }
}
