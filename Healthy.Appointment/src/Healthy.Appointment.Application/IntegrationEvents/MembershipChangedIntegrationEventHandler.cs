using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.membership-changed</c> dans <c>establishment_practitioners</c> (D4) : rôles et statut de l'appartenance. Idempotent : l'identifiant de l'appartenance est la clé,
/// un événement plus ancien que l'état courant est ignoré.
/// </summary>
public sealed class MembershipChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<MembershipChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<MembershipChangedIntegrationEvent>
{
    public async Task HandleAsync(MembershipChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.membership-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetMembershipAsync(integrationEvent.MembershipId, cancellationToken);
            if (existing is null)
            {
                await repository.AddMembershipAsync(
                    AgendaPractitioner.Create(
                        integrationEvent.MembershipId, establishmentId, integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn),
                    cancellationToken);
            }
            else if (!existing.Apply(integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Membership {MembershipId} event is older than the current state; ignored.", integrationEvent.MembershipId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (integrationEvent.ProfessionalId is { } professionalId)
                await recalculator.RecomputeAsync(professionalId, cancellationToken);
        }
    }
}
