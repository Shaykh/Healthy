using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>compliance.verification-document-added</c> : projette l'identifiant et le genre des justificatifs d'un professionnel (jamais leur contenu) pour contrôler
/// la soumission (RG-010) et alimenter la file de vérification. Idempotent par identifiant de justificatif ; les justificatifs d'établissement sont ignorés.
/// </summary>
public sealed class VerificationDocumentAddedIntegrationEventHandler(IProfessionalRepository professionals, IUnitOfWork unitOfWork, ILogger<VerificationDocumentAddedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<VerificationDocumentAddedIntegrationEvent>
{
    public async Task HandleAsync(VerificationDocumentAddedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(integrationEvent.SubjectKind, DocumentKinds.ProfessionalSubject, StringComparison.Ordinal))
            return;

        var added = await professionals.AddDocumentIfAbsentAsync(
            ProfessionalDocument.Create(integrationEvent.DocumentId, integrationEvent.SubjectId, integrationEvent.Kind), cancellationToken);
        if (!added)
        {
            logger.LogInformation("Document {DocumentId} already projected; event ignored.", integrationEvent.DocumentId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
