using Healthy.Directory.Application.Abstractions;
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

namespace Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;

/// <summary>
/// Crée la version suivante des paramètres (bornes de <c>EstablishmentSettingsBounds</c>, RG-082 et RG-083) et publie
/// <c>directory.establishment-settings-changed</c> avec les valeurs effectives (D11). La non-rétroactivité est appliquée par Appointment à la réservation.
/// </summary>
public sealed class UpdateEstablishmentSettingsCommandHandler(
    IEstablishmentRepository repository,
    IAccessGuard accessGuard,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    TimeProvider timeProvider) : ICommandHandler<UpdateEstablishmentSettingsCommand, Result<EstablishmentSettingsResponse>>
{
    public async Task<Result<EstablishmentSettingsResponse>> HandleAsync(UpdateEstablishmentSettingsCommand command, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(command.EstablishmentId), repository, command.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<EstablishmentSettingsResponse>(loaded.Error);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var current = await repository.GetCurrentSettingsAsync(command.EstablishmentId, cancellationToken);
        if (current is null)
        {
            current = EstablishmentSettings.CreateDefault(command.EstablishmentId, now);
            await repository.AddSettingsAsync(current, cancellationToken);
        }

        var next = EstablishmentSettings.CreateNext(
            current,
            command.BookingHorizonDays ?? current.BookingHorizonDays,
            command.MinimumNoticeHours ?? current.MinimumNoticeHours,
            command.FreeCancellationHours ?? current.FreeCancellationHours,
            command.OnSitePaymentAllowed ?? current.OnSitePaymentAllowed,
            command.DepositPercent ?? current.DepositPercent,
            command.Reminders ?? current.Reminders,
            user.Subject,
            now);
        if (next.IsFailure)
            return Result.Failure<EstablishmentSettingsResponse>(next.Error);

        var settings = next.Value;
        await repository.AddSettingsAsync(settings, cancellationToken);
        await outboxWriter.EnqueueAsync(
            "directory.establishment-settings-changed",
            new EstablishmentSettingsChangedIntegrationEvent
            {
                EstablishmentId = command.EstablishmentId,
                Settings = new EstablishmentSettingsPayload
                {
                    BookingHorizonDays = settings.BookingHorizonDays,
                    MinimumNoticeHours = settings.MinimumNoticeHours,
                    FreeCancellationHours = settings.FreeCancellationHours,
                    OnSitePaymentAllowed = settings.OnSitePaymentAllowed,
                    DepositPercent = settings.DepositPercent,
                    Reminders = settings.Reminders
                },
                Version = settings.Version,
                EffectiveFrom = settings.EffectiveFrom,
                OccurredOn = now
            },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await projector.RebuildEstablishmentAsync(command.EstablishmentId, cancellationToken);

        return Result.Success(settings.ToResponse());
    }
}
