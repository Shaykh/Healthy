using Healthy.Compliance.Application.DomainEvents.Handlers;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.DomainEvents;

public sealed class VerificationDocumentAddedEventHandlerTests
{
    [Fact]
    public async Task Given_ProfessionalDocument_When_Handled_Then_OutboxEventCarriesIdentifiersAndTypeOnly()
    {
        var outbox = new Mock<IOutboxWriter>();
        VerificationDocumentAddedIntegrationEvent? sent = null;
        outbox.Setup(o => o.EnqueueAsync("compliance.verification-document-added", It.IsAny<VerificationDocumentAddedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback((string _, VerificationDocumentAddedIntegrationEvent e, CancellationToken _) => sent = e)
            .Returns(Task.CompletedTask);
        var documentId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();

        await new VerificationDocumentAddedEventHandler(outbox.Object)
            .HandleAsync(new VerificationDocumentAddedEvent(documentId, "professional", subjectId, "diploma"), CancellationToken.None);

        sent.ShouldNotBeNull();
        (sent.DocumentId, sent.SubjectId, sent.SubjectKind, sent.Kind).ShouldBe((documentId, subjectId, "professional", "diploma"));
        sent.EstablishmentId.ShouldBeNull();
        typeof(VerificationDocumentAddedIntegrationEvent).GetProperties().Select(p => p.Name).ShouldNotContain("FileName");
    }

    [Fact]
    public async Task Given_EstablishmentDocument_When_Handled_Then_EnvelopeCarriesTheEstablishment()
    {
        var outbox = new Mock<IOutboxWriter>();
        VerificationDocumentAddedIntegrationEvent? sent = null;
        outbox.Setup(o => o.EnqueueAsync(It.IsAny<string>(), It.IsAny<VerificationDocumentAddedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback((string _, VerificationDocumentAddedIntegrationEvent e, CancellationToken _) => sent = e)
            .Returns(Task.CompletedTask);
        var establishmentId = Guid.NewGuid();

        await new VerificationDocumentAddedEventHandler(outbox.Object)
            .HandleAsync(new VerificationDocumentAddedEvent(Guid.NewGuid(), "establishment", establishmentId, "establishment_authorisation"), CancellationToken.None);

        sent!.EstablishmentId.ShouldBe(establishmentId);
    }
}
