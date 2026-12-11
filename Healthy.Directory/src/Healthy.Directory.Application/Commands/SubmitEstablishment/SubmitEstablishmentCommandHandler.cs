using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.SubmitEstablishment;

/// <summary>
/// Soumet l'établissement (RG-012) : site complet (commune seule acceptée pour la position), autorisation d'ouverture ou d'exercice connue par
/// <c>compliance.verification-document-added</c>. Publie <c>directory.establishment-submitted</c> (alerte à l'équipe de vérification, D8).
/// </summary>
public sealed class SubmitEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    IAccessGuard accessGuard,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SubmitEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(SubmitEstablishmentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(command.EstablishmentId), repository, command.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<EstablishmentResponse>(loaded.Error);

        var establishment = loaded.Value;
        var sites = await repository.GetSitesAsync(establishment.Id, cancellationToken);
        var documents = await repository.GetDocumentsAsync(establishment.Id, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var submitted = establishment.Submit(
            hasCompleteSite: sites.Any(site => site.IsComplete),
            hasAuthorisation: documents.Any(document => document.Kind == EstablishmentDocument.AuthorisationKind),
            now);
        if (submitted.IsFailure)
            return Result.Failure<EstablishmentResponse>(submitted.Error);

        await outboxWriter.EnqueueAsync(
            "directory.establishment-submitted",
            new EstablishmentSubmittedIntegrationEvent { EstablishmentId = establishment.Id, SubmittedAt = now, OccurredOn = now },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(establishment.ToResponse([]));
    }
}
