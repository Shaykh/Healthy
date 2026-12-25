using Healthy.Compliance.Application.Commands.RepublishConsents;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Compliance;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Commands;

/// <summary>Rattrapage <c>republish-consents</c> : consentements au traitement des données en vigueur, sous le contexte de chaque patient, par l'outbox.</summary>
public sealed class RepublishConsentsCommandHandlerTests
{
    private readonly Mock<IConsentRepository> _repository = new();
    private readonly Mock<IOutboxWriter> _outbox = new();
    private readonly Mock<IEstablishmentContextAccessor> _context = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    [Fact]
    public async Task Given_ActiveAndJustRevokedConsents_When_Republishing_Then_OnlyActiveOnesArePublishedUnderEachPatientContext()
    {
        var (first, revokedMeanwhile) = (Guid.NewGuid(), Guid.NewGuid());
        var consent = Consent.Grant(first, ConsentKinds.DataProcessing, "2026-12", first, new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc)).Value;
        _repository.Setup(r => r.ListPatientIdsWithActiveConsentAsync(ConsentKinds.DataProcessing, It.IsAny<CancellationToken>())).ReturnsAsync([first, revokedMeanwhile]);
        _repository.Setup(r => r.GetActiveAsync(first, ConsentKinds.DataProcessing, It.IsAny<CancellationToken>())).ReturnsAsync(consent);
        var published = new List<ConsentGrantedIntegrationEvent>();
        _outbox.Setup(o => o.EnqueueAsync("compliance.consent-granted", It.IsAny<ConsentGrantedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<string, ConsentGrantedIntegrationEvent, CancellationToken>((_, e, _) => published.Add(e));
        var handler = new RepublishConsentsCommandHandler(_repository.Object, _context.Object, _outbox.Object, _unitOfWork.Object);

        var result = await handler.HandleAsync(new RepublishConsentsCommand(), CancellationToken.None);

        result.Value.ShouldBe(1);
        var message = published.ShouldHaveSingleItem();
        message.ConsentId.ShouldBe(consent.Id);
        message.PatientId.ShouldBe(first);
        message.Kind.ShouldBe("data_processing");
        _context.Verify(c => c.Use(null, first), Times.Once);
        _context.Verify(c => c.Use(null, revokedMeanwhile), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
