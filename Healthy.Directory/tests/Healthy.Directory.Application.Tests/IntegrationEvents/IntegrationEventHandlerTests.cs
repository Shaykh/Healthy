using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.IntegrationEvents;
using Healthy.Directory.Application.Tests.Helpers;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.IntegrationEvents;

/// <summary>Consommateurs de Staff et de Compliance : contexte d'établissement, idempotence, désordre et recalcul de la publication (D10, RG-012, RG-013).</summary>
public sealed class IntegrationEventHandlerTests
{
    private readonly Fakes _fakes = new();

    private MembershipChangedIntegrationEventHandler MembershipHandler() =>
        new(_fakes.Context.Object, _fakes.Repository.Object, _fakes.UnitOfWork.Object, _fakes.Projector.Object, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);

    private VerificationDocumentAddedIntegrationEventHandler DocumentHandler() =>
        new(_fakes.Context.Object, _fakes.Repository.Object, _fakes.UnitOfWork.Object, NullLogger<VerificationDocumentAddedIntegrationEventHandler>.Instance);

    private static MembershipChangedIntegrationEvent Membership(Guid membershipId, Guid establishmentId, Guid professionalId, string status, DateTime at) => new()
    {
        MembershipId = membershipId,
        ProfessionalId = professionalId,
        Roles = ["practitioner"],
        Status = status,
        EstablishmentId = establishmentId,
        OccurredOn = at
    };

    [Fact]
    public async Task Given_MembershipWithoutEstablishment_When_Handled_Then_TheFailureIsPermanent()
    {
        var integrationEvent = new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid(), Roles = ["practitioner"], Status = "active" };

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => MembershipHandler().HandleAsync(integrationEvent));
    }

    [Fact]
    public async Task Given_NewActivePractitionerOfAVerifiedEstablishment_When_Handled_Then_TheEstablishmentIsPublishedUnderItsContext()
    {
        var verified = Fakes.Verified();
        _fakes.Repository.Setup(r => r.GetPractitionerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((EstablishmentPractitioner?)null);
        _fakes.Repository.Setup(r => r.GetAsync(verified.Id, It.IsAny<CancellationToken>())).ReturnsAsync(verified);
        _fakes.Repository.Setup(r => r.CountVerifiedActivePractitionersAsync(verified.Id, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await MembershipHandler().HandleAsync(Membership(Guid.NewGuid(), verified.Id, Guid.NewGuid(), "active", Fakes.Now));

        _fakes.ContextsUsed.ShouldBe([verified.Id]);
        _fakes.Repository.Verify(r => r.AddPractitionerAsync(It.Is<EstablishmentPractitioner>(p => p.EstablishmentId == verified.Id), It.IsAny<CancellationToken>()), Times.Once);
        verified.Status.ShouldBe(EstablishmentStatus.Published);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_StaleMembershipEvent_When_Handled_Then_NothingIsSaved()
    {
        var establishmentId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        var existing = EstablishmentPractitioner.Create(membershipId, establishmentId, Guid.NewGuid(), ["practitioner"], "revoked", Fakes.Now);
        _fakes.Repository.Setup(r => r.GetPractitionerAsync(membershipId, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await MembershipHandler().HandleAsync(Membership(membershipId, establishmentId, existing.ProfessionalId!.Value, "active", Fakes.Now.AddMinutes(-5)));

        existing.Status.ShouldBe("revoked");
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ProfessionalSuspended_When_Handled_Then_EachEstablishmentFallsBackFromPublishedUnderItsOwnContext()
    {
        var professionalId = Guid.NewGuid();
        var first = Fakes.Verified();
        first.RefreshPublication(1);
        var second = Fakes.Verified();
        second.RefreshPublication(1);
        var states = new Mock<IProfessionalStateRepository>();
        states.Setup(s => s.GetAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync(ProfessionalState.Create(professionalId, ProfessionalState.VerifiedStatus, Fakes.Now.AddDays(-1)));
        var lookup = new Mock<IPractitionerEstablishmentLookup>();
        lookup.Setup(l => l.GetEstablishmentIdsAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync([first.Id, second.Id]);
        _fakes.Repository.Setup(r => r.GetAsync(first.Id, It.IsAny<CancellationToken>())).ReturnsAsync(first);
        _fakes.Repository.Setup(r => r.GetAsync(second.Id, It.IsAny<CancellationToken>())).ReturnsAsync(second);
        _fakes.Repository.Setup(r => r.CountVerifiedActivePractitionersAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        var handler = new ProfessionalSuspendedIntegrationEventHandler(
            states.Object, lookup.Object, _fakes.Context.Object, _fakes.Repository.Object, _fakes.UnitOfWork.Object, _fakes.Projector.Object, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = professionalId, OccurredOn = Fakes.Now });

        _fakes.ContextsUsed.ShouldBe([first.Id, second.Id]);
        first.Status.ShouldBe(EstablishmentStatus.Verified);
        second.Status.ShouldBe(EstablishmentStatus.Verified);
    }

    [Fact]
    public async Task Given_VerificationWithdrawn_When_Handled_Then_TheStateIsNoLongerVerifiedAndEachEstablishmentFallsBackFromPublished()
    {
        var professionalId = Guid.NewGuid();
        var establishment = Fakes.Verified();
        establishment.RefreshPublication(1);
        var state = ProfessionalState.Create(professionalId, ProfessionalState.VerifiedStatus, Fakes.Now.AddDays(-1));
        var states = new Mock<IProfessionalStateRepository>();
        states.Setup(s => s.GetAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        var lookup = new Mock<IPractitionerEstablishmentLookup>();
        lookup.Setup(l => l.GetEstablishmentIdsAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync([establishment.Id]);
        _fakes.Repository.Setup(r => r.GetAsync(establishment.Id, It.IsAny<CancellationToken>())).ReturnsAsync(establishment);
        _fakes.Repository.Setup(r => r.CountVerifiedActivePractitionersAsync(establishment.Id, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        await WithdrawnHandler(states, lookup).HandleAsync(new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = professionalId, OccurredOn = Fakes.Now });

        state.IsVerified.ShouldBeFalse();
        state.Status.ShouldBe(ProfessionalState.WithdrawnStatus);
        _fakes.ContextsUsed.ShouldBe([establishment.Id]);
        establishment.Status.ShouldBe(EstablishmentStatus.Verified);
    }

    [Fact]
    public async Task Given_VerificationWithdrawnOlderThanTheState_When_Handled_Then_ItIsIgnored()
    {
        var professionalId = Guid.NewGuid();
        var state = ProfessionalState.Create(professionalId, ProfessionalState.VerifiedStatus, Fakes.Now);
        var states = new Mock<IProfessionalStateRepository>();
        states.Setup(s => s.GetAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        var lookup = new Mock<IPractitionerEstablishmentLookup>();

        await WithdrawnHandler(states, lookup).HandleAsync(new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = professionalId, OccurredOn = Fakes.Now.AddMinutes(-5) });

        state.IsVerified.ShouldBeTrue();
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_UnknownProfessional_When_VerificationWithdrawn_Then_AWithdrawnStateIsCreatedSoALaterOlderVerifiedEventIsIgnored()
    {
        var professionalId = Guid.NewGuid();
        var states = new Mock<IProfessionalStateRepository>();
        var lookup = new Mock<IPractitionerEstablishmentLookup>();
        lookup.Setup(l => l.GetEstablishmentIdsAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await WithdrawnHandler(states, lookup).HandleAsync(new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = professionalId, OccurredOn = Fakes.Now });

        states.Verify(s => s.AddAsync(It.Is<ProfessionalState>(p => p.ProfessionalId == professionalId && !p.IsVerified), It.IsAny<CancellationToken>()), Times.Once);
    }

    private ProfessionalVerificationWithdrawnIntegrationEventHandler WithdrawnHandler(Mock<IProfessionalStateRepository> states, Mock<IPractitionerEstablishmentLookup> lookup) =>
        new(states.Object, lookup.Object, _fakes.Context.Object, _fakes.Repository.Object, _fakes.UnitOfWork.Object, _fakes.Projector.Object, NullLogger<ProfessionalVerificationWithdrawnIntegrationEventHandler>.Instance);

    [Fact]
    public async Task Given_UnknownProfessional_When_Verified_Then_TheStateIsCreated()
    {
        var professionalId = Guid.NewGuid();
        var states = new Mock<IProfessionalStateRepository>();
        var lookup = new Mock<IPractitionerEstablishmentLookup>();
        lookup.Setup(l => l.GetEstablishmentIdsAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var handler = new ProfessionalVerifiedIntegrationEventHandler(
            states.Object, lookup.Object, _fakes.Context.Object, _fakes.Repository.Object, _fakes.UnitOfWork.Object, _fakes.Projector.Object, NullLogger<ProfessionalVerifiedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId, OccurredOn = Fakes.Now });

        states.Verify(s => s.AddAsync(It.Is<ProfessionalState>(p => p.ProfessionalId == professionalId && p.IsVerified), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ProfessionalDocument_When_Handled_Then_ItIsIgnored()
    {
        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "professional", SubjectId = Guid.NewGuid(), Kind = "diploma" });

        _fakes.ContextsUsed.ShouldBeEmpty();
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_EstablishmentAuthorisation_When_Handled_Then_ItIsStoredUnderTheEstablishmentContext()
    {
        var establishmentId = Guid.NewGuid();
        _fakes.Repository.Setup(r => r.AddDocumentIfAbsentAsync(It.IsAny<EstablishmentDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "establishment", SubjectId = establishmentId, Kind = EstablishmentDocument.AuthorisationKind });

        _fakes.ContextsUsed.ShouldBe([establishmentId]);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_DocumentAlreadyKnown_When_Handled_Then_NothingIsSaved()
    {
        _fakes.Repository.Setup(r => r.AddDocumentIfAbsentAsync(It.IsAny<EstablishmentDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await DocumentHandler().HandleAsync(new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "establishment", SubjectId = Guid.NewGuid(), Kind = EstablishmentDocument.AuthorisationKind });

        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
