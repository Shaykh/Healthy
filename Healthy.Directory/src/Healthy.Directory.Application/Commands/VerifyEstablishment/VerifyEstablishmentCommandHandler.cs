using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.VerifyEstablishment;

/// <summary>
/// Valide l'établissement (<c>pending_verification</c> vers <c>verified</c>) ou lève sa suspension (<c>suspended</c> vers <c>verified</c>, D10), puis applique RG-013
/// (<c>published</c> s'il compte un praticien vérifié membre actif). Le contexte d'établissement de la cible est positionné explicitement (D3). Publie
/// <c>directory.establishment-verified</c> et l'action du journal d'audit (D14) dans la même transaction.
/// </summary>
public sealed class VerifyEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    TimeProvider timeProvider) : ICommandHandler<VerifyEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(VerifyEstablishmentCommand command, CancellationToken cancellationToken)
    {
        using (contextAccessor.Use(command.EstablishmentId))
        {
            var establishment = await repository.GetAsync(command.EstablishmentId, cancellationToken);
            if (establishment is null)
                return Result.Failure<EstablishmentResponse>(DirectoryErrors.EstablishmentNotFound(command.EstablishmentId));

            var liftingSuspension = establishment.Status == EstablishmentStatus.Suspended;
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var verified = establishment.Verify(now);
            if (verified.IsFailure)
                return Result.Failure<EstablishmentResponse>(verified.Error);

            var practitioners = await repository.CountVerifiedActivePractitionersAsync(establishment.Id, cancellationToken);
            establishment.RefreshPublication(practitioners);

            await outboxWriter.EnqueueAsync(
                "directory.establishment-verified",
                new EstablishmentVerifiedIntegrationEvent { EstablishmentId = establishment.Id, Name = establishment.Name, VerifiedAt = now, OccurredOn = now },
                cancellationToken);
            await outboxWriter.EnqueueAsync(
                AdminAuditEvents.RoutingKey,
                AdminAuditEvents.Create(user, liftingSuspension ? "lift-suspension" : "verify", "establishment", establishment.Id.ToString(), null, now, establishment.Id),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await projector.RebuildEstablishmentAsync(command.EstablishmentId, cancellationToken);

            return Result.Success(establishment.ToResponse(establishment.PublicationBlockers(practitioners)));
        }
    }
}
