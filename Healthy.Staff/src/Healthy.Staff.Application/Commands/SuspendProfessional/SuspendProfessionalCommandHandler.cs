using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.SuspendProfessional;

/// <summary>Suspend le professionnel (RG-015, D10) : publie <c>staff.professional-suspended</c> (avec <c>CancelUpcomingAppointments</c>) et l'audit <c>suspend</c> dans la même transaction.</summary>
public sealed class SuspendProfessionalCommandHandler(
    IProfessionalRepository professionals,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SuspendProfessionalCommand, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(SuspendProfessionalCommand command, CancellationToken cancellationToken)
    {
        var professional = await professionals.GetAsync(command.ProfessionalId, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(command.ProfessionalId));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var suspended = professional.Suspend(command.Reason, command.Until, now);
        if (suspended.IsFailure)
            return Result.Failure<ProfessionalResponse>(suspended.Error);

        await outboxWriter.EnqueueAsync(
            "staff.professional-suspended",
            new ProfessionalSuspendedIntegrationEvent
            {
                ProfessionalId = professional.Id,
                Reason = professional.SuspensionReason ?? string.Empty,
                Until = command.Until,
                CancelUpcomingAppointments = command.CancelUpcomingAppointments,
                OccurredOn = now
            },
            cancellationToken);
        await outboxWriter.EnqueueAsync(
            AdminAuditEvents.RoutingKey,
            AdminAuditEvents.Create(user, "suspend", "professional", professional.Id.ToString(), professional.SuspensionReason, now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(professional.ToResponse(await professionals.GetDocumentsAsync(professional.Id, cancellationToken)));
    }
}
