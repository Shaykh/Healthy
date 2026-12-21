using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.IntegrationEvents;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Search;

/// <summary>Consommateurs de la projection de recherche (D4, D1, D9) : mise à jour de la projection, recalcul par clé, désordre et rejeu.</summary>
public sealed class SearchProjectionConsumerTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    private readonly Mock<ISearchProjectionRepository> _projections = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ISearchProjector> _projector = new();

    public SearchProjectionConsumerTests() =>
        _projections.Setup(p => p.GetEstablishmentsAcceptingCmuAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

    private ProfessionalProfileChangedIntegrationEventHandler ProfileHandler() =>
        new(_projections.Object, _unitOfWork.Object, _projector.Object, NullLogger<ProfessionalProfileChangedIntegrationEventHandler>.Instance);

    private ActChangedIntegrationEventHandler ActHandler() =>
        new(_projections.Object, _unitOfWork.Object, _projector.Object, NullLogger<ActChangedIntegrationEventHandler>.Instance);

    private SlotsChangedIntegrationEventHandler SlotsHandler() =>
        new(_projections.Object, _unitOfWork.Object, _projector.Object, NullLogger<SlotsChangedIntegrationEventHandler>.Instance);

    private CoverageCatalogImportedIntegrationEventHandler CoverageHandler() =>
        new(_projections.Object, _unitOfWork.Object, _projector.Object, NullLogger<CoverageCatalogImportedIntegrationEventHandler>.Instance);

    private static ProfessionalProfileChangedIntegrationEvent Profile(Guid professionalId, string? gender = "female", DateTime? at = null) => new()
    {
        ProfessionalId = professionalId,
        DisplayName = "Awa Konan",
        Gender = gender,
        Profession = "doctor",
        SpecialtyCodes = ["pediatrie"],
        Bio = "Bio",
        OccurredOn = at ?? T0
    };

    [Fact]
    public async Task Given_NewProfile_When_Handled_Then_TheProfileIsStoredAndThePractitionerIsRecalculated()
    {
        var professionalId = Guid.NewGuid();

        await ProfileHandler().HandleAsync(Profile(professionalId));

        _projections.Verify(p => p.AddProfileAsync(It.Is<PractitionerProfile>(x => x.ProfessionalId == professionalId && x.DisplayName == "Awa Konan" && x.Gender == "female"), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildProfessionalAsync(professionalId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_GenderOutsideTheClosedList_When_Handled_Then_ItIsStoredAsNotProvided()
    {
        var professionalId = Guid.NewGuid();

        await ProfileHandler().HandleAsync(Profile(professionalId, gender: "other"));

        _projections.Verify(p => p.AddProfileAsync(It.Is<PractitionerProfile>(x => x.Gender == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_OlderProfileEvent_When_Handled_Then_NothingIsSavedNorRecalculated()
    {
        var professionalId = Guid.NewGuid();
        var current = PractitionerProfile.Create(professionalId, "Nom récent", "female", "doctor", [], null, T0);
        _projections.Setup(p => p.GetProfileAsync(professionalId, It.IsAny<CancellationToken>())).ReturnsAsync(current);

        await ProfileHandler().HandleAsync(Profile(professionalId, at: T0.AddHours(-1)));

        current.DisplayName.ShouldBe("Nom récent");
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _projector.Verify(p => p.RebuildProfessionalAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ActWithoutEstablishment_When_Handled_Then_TheFailureIsPermanent()
    {
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => ActHandler().HandleAsync(new ActChangedIntegrationEvent { ActId = Guid.NewGuid(), ProfessionalId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task Given_NewAct_When_Handled_Then_TheActIsStoredAndTheEstablishmentIsRecalculated()
    {
        var establishmentId = Guid.NewGuid();
        var integrationEvent = new ActChangedIntegrationEvent
        {
            ActId = Guid.NewGuid(),
            ProfessionalId = Guid.NewGuid(),
            EstablishmentId = establishmentId,
            Label = "Consultation",
            DurationMinutes = 30,
            FeeXof = 15000,
            OccurredOn = T0
        };

        await ActHandler().HandleAsync(integrationEvent);

        _projections.Verify(p => p.AddActAsync(It.Is<PublicAct>(a => a.EstablishmentId == establishmentId && a.FeeXof == 15000 && !a.Deleted), It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildEstablishmentAsync(establishmentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_OlderActEvent_When_Handled_Then_ItIsIgnored()
    {
        var actId = Guid.NewGuid();
        var establishmentId = Guid.NewGuid();
        _projections.Setup(p => p.GetActAsync(actId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PublicAct.Create(actId, Guid.NewGuid(), establishmentId, "Consultation", 30, 15000, 0, false, true, true, T0));

        await ActHandler().HandleAsync(new ActChangedIntegrationEvent { ActId = actId, EstablishmentId = establishmentId, FeeXof = 1, OccurredOn = T0.AddMinutes(-1) });

        _projector.Verify(p => p.RebuildEstablishmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SlotsChangedWithoutAnyDisponibility_When_Handled_Then_TheAvailabilityIsStoredAsNullAndThePractitionerIsRecalculated()
    {
        var professionalId = Guid.NewGuid();
        var siteId = Guid.NewGuid();

        await SlotsHandler().HandleAsync(new SlotsChangedIntegrationEvent { ProfessionalId = professionalId, SiteId = siteId, NextAvailableAt = null, OccurredOn = T0 });

        _projections.Verify(p => p.AddAvailabilityAsync(It.Is<PractitionerAvailability>(a => a.ProfessionalId == professionalId && a.SiteId == siteId && a.NextAvailableAt == null), It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildProfessionalAsync(professionalId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_FirstCatalogue_When_Handled_Then_EveryConventionedEstablishmentIsRecalculated()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        await CoverageHandler().HandleAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = T0, ConventionedEstablishmentIds = [first, second] });

        _projections.Verify(p => p.AddCoverageStateAsync(It.IsAny<CoverageCatalogState>(), It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildEstablishmentAsync(first, It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildEstablishmentAsync(second, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NewCatalogue_When_Handled_Then_OnlyAddedOrRemovedEstablishmentsAreRecalculated()
    {
        var kept = Guid.NewGuid();
        var removed = Guid.NewGuid();
        var added = Guid.NewGuid();
        _projections.Setup(p => p.GetCoverageStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(CoverageCatalogState.Create(Guid.NewGuid(), T0, [kept, removed]));
        _projections.Setup(p => p.GetEstablishmentsAcceptingCmuAsync(It.IsAny<CancellationToken>())).ReturnsAsync([kept, removed]);

        await CoverageHandler().HandleAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = T0.AddDays(1), ConventionedEstablishmentIds = [kept, added] });

        _projector.Verify(p => p.RebuildEstablishmentAsync(kept, It.IsAny<CancellationToken>()), Times.Never);
        _projector.Verify(p => p.RebuildEstablishmentAsync(removed, It.IsAny<CancellationToken>()), Times.Once);
        _projector.Verify(p => p.RebuildEstablishmentAsync(added, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_OlderCatalogue_When_Handled_Then_ItIsIgnored()
    {
        _projections.Setup(p => p.GetCoverageStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(CoverageCatalogState.Create(Guid.NewGuid(), T0, [Guid.NewGuid()]));

        await CoverageHandler().HandleAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = T0.AddDays(-1), ConventionedEstablishmentIds = [Guid.NewGuid()] });

        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _projector.Verify(p => p.RebuildEstablishmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndTheEstablishmentIsRecalculated()
    {
        var actId = Guid.NewGuid();
        var establishmentId = Guid.NewGuid();
        var oldPractitioner = Guid.NewGuid();
        var newPractitioner = Guid.NewGuid();
        var act = PublicAct.Create(actId, oldPractitioner, establishmentId, "Consultation", 30, 15000, 0, false, true, false, T0);
        _projections.Setup(p => p.GetActAsync(actId, It.IsAny<CancellationToken>())).ReturnsAsync(act);

        await ActHandler().HandleAsync(new ActChangedIntegrationEvent
        {
            ActId = actId,
            ProfessionalId = newPractitioner,
            EstablishmentId = establishmentId,
            Label = "Consultation",
            DurationMinutes = 30,
            FeeXof = 15000,
            OccurredOn = T0.AddMinutes(1)
        });

        act.ProfessionalId.ShouldBe(newPractitioner);
        _projector.Verify(p => p.RebuildEstablishmentAsync(establishmentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_RebuildFailsMidway_When_TheSameEventIsRetried_Then_EveryChangedEstablishmentIsRecalculated()
    {
        var old = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var added = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var state = CoverageCatalogState.Create(Guid.NewGuid(), T0, old);
        _projections.Setup(p => p.GetCoverageStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(state);
        // Les lignes de recherche n'ont pas encore été recalculées : elles portent toujours l'ancien état.
        _projections.Setup(p => p.GetEstablishmentsAcceptingCmuAsync(It.IsAny<CancellationToken>())).ReturnsAsync(old);
        var calls = 0;
        var rebuilt = new List<Guid>();
        _projector.Setup(p => p.RebuildEstablishmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, CancellationToken _) =>
            {
                if (++calls == 2)
                    throw new InvalidOperationException("transient");
                rebuilt.Add(id);
                return Task.CompletedTask;
            });
        var integrationEvent = new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = T0.AddDays(1), ConventionedEstablishmentIds = added };

        await Should.ThrowAsync<InvalidOperationException>(() => CoverageHandler().HandleAsync(integrationEvent));
        rebuilt.Clear();
        await CoverageHandler().HandleAsync(integrationEvent);

        rebuilt.OrderBy(x => x).ShouldBe(old.Concat(added).OrderBy(x => x));
    }
}
