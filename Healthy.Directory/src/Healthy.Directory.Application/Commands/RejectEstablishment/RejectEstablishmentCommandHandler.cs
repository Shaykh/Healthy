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

namespace Healthy.Directory.Application.Commands.RejectEstablishment;

/// <summary>Refuse l'établissement en examen avec un motif obligatoire ; publie <c>directory.establishment-rejected</c> et l'audit (D14).</summary>
public sealed class RejectEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RejectEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(RejectEstablishmentCommand command, CancellationToken cancellationToken)
    {
        using (contextAccessor.Use(command.EstablishmentId))
        {
            var establishment = await repository.GetAsync(command.EstablishmentId, cancellationToken);
            if (establishment is null)
                return Result.Failure<EstablishmentResponse>(DirectoryErrors.EstablishmentNotFound(command.EstablishmentId));

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var rejected = establishment.Reject(command.Reason ?? string.Empty, now);
            if (rejected.IsFailure)
                return Result.Failure<EstablishmentResponse>(rejected.Error);

            await outboxWriter.EnqueueAsync(
                "directory.establishment-rejected",
                new EstablishmentRejectedIntegrationEvent
                {
                    EstablishmentId = establishment.Id,
                    Name = establishment.Name,
                    Reason = establishment.RejectionReason!,
                    RejectedAt = now,
                    OccurredOn = now
                },
                cancellationToken);
            await outboxWriter.EnqueueAsync(
                AdminAuditEvents.RoutingKey,
                AdminAuditEvents.Create(user, "reject", "establishment", establishment.Id.ToString(), establishment.RejectionReason, now, establishment.Id),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(establishment.ToResponse([]));
        }
    }
}
