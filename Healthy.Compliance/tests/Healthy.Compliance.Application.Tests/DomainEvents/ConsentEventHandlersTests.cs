using Healthy.Compliance.Application.DomainEvents.Handlers;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.DomainEvents;

public sealed class ConsentEventHandlersTests
{
    [Fact]
    public async Task Given_ConsentGranted_When_Handled_Then_OutboxEventCarriesIdentifiersKindAndVersionOnly()
    {
        var outbox = new Mock<IOutboxWriter>();
        ConsentGrantedIntegrationEvent? sent = null;
        outbox.Setup(o => o.EnqueueAsync(ConsentGrantedEventHandler.RoutingKey, It.IsAny<ConsentGrantedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback((string _, ConsentGrantedIntegrationEvent e, CancellationToken _) => sent = e)
            .Returns(Task.CompletedTask);
        var (consentId, patientId, grantedBy) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        await new ConsentGrantedEventHandler(outbox.Object)
            .HandleAsync(new ConsentGrantedEvent(consentId, patientId, "data_processing", "2026-12", grantedBy), CancellationToken.None);

        sent.ShouldNotBeNull();
        (sent.ConsentId, sent.PatientId, sent.Kind, sent.Version, sent.GrantedByPatientId)
            .ShouldBe((consentId, patientId, "data_processing", "2026-12", grantedBy));
        ConsentGrantedEventHandler.RoutingKey.ShouldBe("compliance.consent-granted");
    }

    [Fact]
    public async Task Given_ConsentRevoked_When_Handled_Then_OutboxEventKeepsTheOriginalGrantor()
    {
        var outbox = new Mock<IOutboxWriter>();
        ConsentRevokedIntegrationEvent? sent = null;
        outbox.Setup(o => o.EnqueueAsync(ConsentRevokedEventHandler.RoutingKey, It.IsAny<ConsentRevokedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback((string _, ConsentRevokedIntegrationEvent e, CancellationToken _) => sent = e)
            .Returns(Task.CompletedTask);
        var (consentId, patientId, grantedBy) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        await new ConsentRevokedEventHandler(outbox.Object)
            .HandleAsync(new ConsentRevokedEvent(consentId, patientId, "terms_of_use", "2026-12", grantedBy), CancellationToken.None);

        sent.ShouldNotBeNull();
        (sent.ConsentId, sent.PatientId, sent.Kind, sent.Version, sent.GrantedByPatientId)
            .ShouldBe((consentId, patientId, "terms_of_use", "2026-12", grantedBy));
        ConsentRevokedEventHandler.RoutingKey.ShouldBe("compliance.consent-revoked");
    }
}
