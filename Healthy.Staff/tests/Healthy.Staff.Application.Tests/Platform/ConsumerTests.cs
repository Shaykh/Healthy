using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.IntegrationEvents;
using Healthy.Staff.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Consommateurs de Staff : création d'établissement (RG-016, D9), référentiels (D15), justificatifs (RG-010), octroi de <c>practitioner</c> (RG-011).</summary>
public sealed class ConsumerTests
{
    private readonly PlatformFakes _fakes = new();

    private EstablishmentCreatedIntegrationEventHandler CreatedHandler() =>
        new(_fakes.ContextAccessor.Object, _fakes.Professionals.Object, _fakes.Memberships.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time, NullLogger<EstablishmentCreatedIntegrationEventHandler>.Instance);

    private static EstablishmentCreatedIntegrationEvent Created(string kind) =>
        new() { EstablishmentId = PlatformFakes.Establishment, Kind = kind, CreatedByKeycloakUserId = "kc-user-1", OccurredOn = PlatformFakes.Now };

    [Fact]
    public async Task Given_VerifiedCreatorOfAPractice_When_EstablishmentCreated_Then_HeIsAdminAndPractitionerUnderTheEstablishmentContext()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        await CreatedHandler().HandleAsync(Created("practice"));

        _fakes.ContextsUsed.ShouldBe([PlatformFakes.Establishment]);
        _fakes.Memberships.Verify(m => m.AddAsync(
            It.Is<Membership>(x => x.ProfessionalId == professional.Id && x.Roles.SequenceEqual(new[] { "establishment_admin", "practitioner" }) && !x.PendingPractitionerGrant),
            It.IsAny<CancellationToken>()), Times.Once);
        var changed = PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Single();
        (changed.Status, changed.EstablishmentId).ShouldBe(("active", (Guid?)PlatformFakes.Establishment));
    }

    [Fact]
    public async Task Given_UnverifiedCreatorOfAPractice_When_EstablishmentCreated_Then_PractitionerIsPromisedForHisVerification()
    {
        var professional = PlatformFakes.DraftProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        await CreatedHandler().HandleAsync(Created("practice"));

        _fakes.Memberships.Verify(m => m.AddAsync(
            It.Is<Membership>(x => x.Roles.SequenceEqual(new[] { "establishment_admin" }) && x.PendingPractitionerGrant), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_CreatorOfAClinic_When_EstablishmentCreated_Then_OnlyAdmin()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);

        await CreatedHandler().HandleAsync(Created("clinic"));

        _fakes.Memberships.Verify(m => m.AddAsync(
            It.Is<Membership>(x => x.Roles.SequenceEqual(new[] { "establishment_admin" }) && !x.PendingPractitionerGrant), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_CreatorWithoutProfile_When_EstablishmentCreated_Then_MinimalProfileIsCreatedWithoutRegisteredEvent()
    {
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync((Professional?)null);

        await CreatedHandler().HandleAsync(Created("practice"));

        _fakes.Professionals.Verify(p => p.AddAsync(It.Is<Professional>(x => x.KeycloakUserId == "kc-user-1" && x.RegisteredAt == null), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["staff.membership-changed"]);
    }

    [Fact]
    public async Task Given_CreatorAlreadyMember_When_EventReplayed_Then_NothingIsWritten()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        _fakes.Professionals.Setup(p => p.GetByKeycloakUserIdAsync("kc-user-1", It.IsAny<CancellationToken>())).ReturnsAsync(professional);
        _fakes.Memberships.Setup(m => m.FindOpenByProfessionalAsync(professional.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Membership.CreateActive(PlatformFakes.Establishment, professional.Id, "x@y.ci", ["establishment_admin"], false, PlatformFakes.Now));

        await CreatedHandler().HandleAsync(Created("practice"));

        _fakes.Memberships.Verify(m => m.AddAsync(It.IsAny<Membership>(), It.IsAny<CancellationToken>()), Times.Never);
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_EventWithoutEstablishment_When_Handled_Then_FailureIsPermanent()
    {
        await Should.ThrowAsync<PermanentIntegrationEventException>(
            () => CreatedHandler().HandleAsync(new EstablishmentCreatedIntegrationEvent { Kind = "practice", CreatedByKeycloakUserId = "kc" }));
    }

    private ReferentialChangedIntegrationEventHandler ReferentialHandler() =>
        new(_fakes.Professionals.Object, _fakes.UnitOfWork.Object, NullLogger<ReferentialChangedIntegrationEventHandler>.Instance);

    [Fact]
    public async Task Given_NewReferentialEntry_When_Changed_Then_ItIsProjected()
    {
        _fakes.Professionals.Setup(p => p.GetReferentialsAsync("professions", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await ReferentialHandler().HandleAsync(new ReferentialChangedIntegrationEvent { Kind = "professions", Code = "medecin", Active = true, RequiresOrderRegistration = true, OccurredOn = PlatformFakes.Now });

        _fakes.Professionals.Verify(p => p.AddReferentialAsync(
            It.Is<ReferentialProjection>(x => x.Code == "medecin" && x.Active && x.RequiresOrderRegistration), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_CommuneChange_When_Handled_Then_ItIsIgnored()
    {
        await ReferentialHandler().HandleAsync(new ReferentialChangedIntegrationEvent { Kind = "communes", Code = "cocody", Active = true });

        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ExistingEntry_When_Deactivated_Then_ProjectionIsUpdatedAndStaleEventsAreIgnored()
    {
        var entry = ReferentialProjection.Create("specialties", "orl", true, false, PlatformFakes.Now);
        _fakes.Professionals.Setup(p => p.GetReferentialsAsync("specialties", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync([entry]);

        await ReferentialHandler().HandleAsync(new ReferentialChangedIntegrationEvent { Kind = "specialties", Code = "orl", Active = false, OccurredOn = PlatformFakes.Now.AddMinutes(-5) });
        entry.Active.ShouldBeTrue();
        await ReferentialHandler().HandleAsync(new ReferentialChangedIntegrationEvent { Kind = "specialties", Code = "orl", Active = false, OccurredOn = PlatformFakes.Now.AddMinutes(5) });
        entry.Active.ShouldBeFalse();
    }

    private VerificationDocumentAddedIntegrationEventHandler DocumentHandler() =>
        new(_fakes.Professionals.Object, _fakes.UnitOfWork.Object, NullLogger<VerificationDocumentAddedIntegrationEventHandler>.Instance);

    [Fact]
    public async Task Given_ProfessionalDocument_When_Added_Then_ItIsProjectedOnce()
    {
        var professionalId = Guid.NewGuid();
        _fakes.Professionals.Setup(p => p.AddDocumentIfAbsentAsync(It.IsAny<ProfessionalDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "professional", SubjectId = professionalId, Kind = "diploma" });

        _fakes.Professionals.Verify(p => p.AddDocumentIfAbsentAsync(It.Is<ProfessionalDocument>(d => d.ProfessionalId == professionalId && d.Kind == "diploma"), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_EstablishmentDocumentOrDuplicate_When_Added_Then_NothingIsSaved()
    {
        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "establishment", SubjectId = Guid.NewGuid(), Kind = "establishment_authorisation" });
        _fakes.Professionals.Setup(p => p.AddDocumentIfAbsentAsync(It.IsAny<ProfessionalDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "professional", SubjectId = Guid.NewGuid(), Kind = "diploma" });

        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private ProfessionalVerifiedIntegrationEventHandler GrantHandler() =>
        new(_fakes.Memberships.Object, _fakes.ContextAccessor.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time, NullLogger<ProfessionalVerifiedIntegrationEventHandler>.Instance);

    [Fact]
    public async Task Given_CreatorOfAPracticeBeforeVerification_When_VerifiedEventHandled_Then_PractitionerIsGrantedUnderEachEstablishmentContext()
    {
        var professional = PlatformFakes.VerifiedProfessional();
        var second = Guid.NewGuid();
        var membershipA = Membership.CreateActive(PlatformFakes.Establishment, professional.Id, "a@b.ci", ["establishment_admin"], true, PlatformFakes.Now);
        var membershipB = Membership.CreateActive(second, professional.Id, "a@b.ci", ["establishment_admin"], true, PlatformFakes.Now);
        _fakes.Memberships.Setup(m => m.GetPendingPractitionerLinksAsync(professional.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([MembershipLink.From(membershipA), MembershipLink.From(membershipB)]);
        _fakes.Memberships.Setup(m => m.GetAsync(membershipA.Id, It.IsAny<CancellationToken>())).ReturnsAsync(membershipA);
        _fakes.Memberships.Setup(m => m.GetAsync(membershipB.Id, It.IsAny<CancellationToken>())).ReturnsAsync(membershipB);

        await GrantHandler().HandleAsync(new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professional.Id, Profession = "medecin", OccurredOn = PlatformFakes.Now });

        _fakes.ContextsUsed.ShouldBe([PlatformFakes.Establishment, second]);
        membershipA.Roles.ShouldContain("practitioner");
        membershipB.Roles.ShouldContain("practitioner");
        PlatformFakes.Events<MembershipChangedIntegrationEvent>(_fakes.Enqueued, "staff.membership-changed").Select(e => e.EstablishmentId).ShouldBe([PlatformFakes.Establishment, second]);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_NoPendingGrant_When_VerifiedEventHandled_Then_NothingHappens()
    {
        _fakes.Memberships.Setup(m => m.GetPendingPractitionerLinksAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await GrantHandler().HandleAsync(new ProfessionalVerifiedIntegrationEvent { ProfessionalId = Guid.NewGuid() });

        _fakes.Enqueued.ShouldBeEmpty();
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
