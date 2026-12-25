using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.act-changed</c> dans <c>acts</c> (D4) : durée, tarif, acompte et réservation en ligne des actes, pierre tombale pour un acte supprimé. Idempotent : l'identifiant de l'acte est
/// la clé et un événement plus ancien que l'état courant est ignoré. Le contexte d'établissement de l'événement est positionné avant tout accès (DAT § 3). Rejouer la publication
/// des actes (<c>republish-directory</c> de Staff) n'a aucun effet de bord : l'état reçu est identique, aucun rendez-vous ni période occupée n'est touché.
/// </summary>
public sealed class ActChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<ActChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<ActChangedIntegrationEvent>
{
    public async Task HandleAsync(ActChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.act-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetActAsync(integrationEvent.ActId, cancellationToken);
            if (existing is null)
            {
                await repository.AddActAsync(
                    AgendaAct.Create(
                        integrationEvent.ActId, establishmentId, integrationEvent.ProfessionalId, integrationEvent.Label, integrationEvent.DurationMinutes,
                        integrationEvent.OnlineBooking, integrationEvent.Deleted, integrationEvent.OccurredOn, integrationEvent.FeeXof, integrationEvent.DepositXof),
                    cancellationToken);
            }
            else if (!existing.Apply(
                integrationEvent.ProfessionalId, integrationEvent.Label, integrationEvent.DurationMinutes, integrationEvent.OnlineBooking, integrationEvent.Deleted, integrationEvent.OccurredOn, integrationEvent.FeeXof, integrationEvent.DepositXof))
            {
                logger.LogInformation("Act {ActId} event is older than the current state; ignored.", integrationEvent.ActId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await recalculator.RecomputeAsync(integrationEvent.ProfessionalId, cancellationToken);
        }
    }
}
