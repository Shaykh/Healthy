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

namespace Healthy.Directory.Application.Commands.SuspendEstablishment;

/// <summary>
/// Suspend l'établissement (motif obligatoire, <c>until</c> facultatif) ; publie <c>directory.establishment-suspended</c> avec
/// <c>CancelUpcomingAppointments</c> (consommé par Appointment et Payment aux itérations 16 et 17) et l'audit (D14).
/// </summary>
public sealed class SuspendEstablishmentCommandHandler(
    IEstablishmentRepository repository,
    ICurrentUser user,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    TimeProvider timeProvider) : ICommandHandler<SuspendEstablishmentCommand, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(SuspendEstablishmentCommand command, CancellationToken cancellationToken)
    {
        using (contextAccessor.Use(command.EstablishmentId))
        {
            var establishment = await repository.GetAsync(command.EstablishmentId, cancellationToken);
            if (establishment is null)
                return Result.Failure<EstablishmentResponse>(DirectoryErrors.EstablishmentNotFound(command.EstablishmentId));

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var suspended = establishment.Suspend(command.Reason ?? string.Empty, command.Until, now);
            if (suspended.IsFailure)
                return Result.Failure<EstablishmentResponse>(suspended.Error);

            await outboxWriter.EnqueueAsync(
                "directory.establishment-suspended",
                new EstablishmentSuspendedIntegrationEvent
                {
                    EstablishmentId = establishment.Id,
                    Name = establishment.Name,
                    Reason = establishment.SuspensionReason!,
                    Until = command.Until,
                    CancelUpcomingAppointments = command.CancelUpcomingAppointments,
                    OccurredOn = now
                },
                cancellationToken);
            await outboxWriter.EnqueueAsync(
                AdminAuditEvents.RoutingKey,
                AdminAuditEvents.Create(user, "suspend", "establishment", establishment.Id.ToString(), establishment.SuspensionReason, now, establishment.Id),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await projector.RebuildEstablishmentAsync(command.EstablishmentId, cancellationToken);

            return Result.Success(establishment.ToResponse([]));
        }
    }
}
