using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>directory.establishment-settings-changed</c> dans <c>booking_settings</c> (D4) : horizon de réservation et délai minimal (RG-030, RG-031), délai d'annulation gratuite (RG-036) et paiement sur place (D5), pourcentage d'acompte (itération 17). Une ligne par
/// établissement ; une version plus ancienne que celle déjà appliquée est ignorée (rejeu et désordre sans effet).
/// </summary>
public sealed class EstablishmentSettingsChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<EstablishmentSettingsChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentSettingsChangedIntegrationEvent>
{
    public async Task HandleAsync(EstablishmentSettingsChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("directory.establishment-settings-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetSettingsAsync(cancellationToken);
            if (existing is null)
            {
                await repository.AddSettingsAsync(
                    BookingSettings.Create(establishmentId, integrationEvent.Settings.BookingHorizonDays, integrationEvent.Settings.MinimumNoticeHours, integrationEvent.Version,
                        integrationEvent.Settings.FreeCancellationHours, integrationEvent.Settings.OnSitePaymentAllowed, integrationEvent.Settings.DepositPercent),
                    cancellationToken);
            }
            else if (!existing.Apply(
                integrationEvent.Settings.BookingHorizonDays, integrationEvent.Settings.MinimumNoticeHours, integrationEvent.Version,
                integrationEvent.Settings.FreeCancellationHours, integrationEvent.Settings.OnSitePaymentAllowed, integrationEvent.Settings.DepositPercent))
            {
                logger.LogInformation("Settings version {Version} of establishment {EstablishmentId} is older than the current state; ignored.", integrationEvent.Version, establishmentId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await recalculator.RecomputeEstablishmentAsync(cancellationToken);
        }
    }
}
