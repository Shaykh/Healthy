using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Compliance;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>compliance.verification-document-added</c> pour un établissement (RG-012) : seule la présence d'un justificatif d'un type donné est conservée.
/// Les justificatifs de professionnels concernent Staff et sont ignorés. Idempotent : l'identifiant du justificatif est la clé.
/// </summary>
public sealed class VerificationDocumentAddedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IUnitOfWork unitOfWork,
    ILogger<VerificationDocumentAddedIntegrationEventHandler> logger) : IIntegrationEventHandler<VerificationDocumentAddedIntegrationEvent>
{
    public const string EstablishmentSubject = "establishment";

    public async Task HandleAsync(VerificationDocumentAddedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.SubjectKind != EstablishmentSubject)
            return;

        using (contextAccessor.Use(integrationEvent.SubjectId))
        {
            var added = await repository.AddDocumentIfAbsentAsync(
                EstablishmentDocument.Create(integrationEvent.DocumentId, integrationEvent.SubjectId, integrationEvent.Kind), cancellationToken);
            if (!added)
            {
                logger.LogInformation("Document {DocumentId} is already known; skipping (idempotent).", integrationEvent.DocumentId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
