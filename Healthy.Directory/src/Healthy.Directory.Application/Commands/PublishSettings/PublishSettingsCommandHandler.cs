using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.PublishSettings;

/// <summary>
/// Republie la version <b>en vigueur</b> des paramètres de chaque établissement non supprimé, sous son contexte, établissement par établissement. Aucune version n'est créée : le numéro est inchangé,
/// les consommateurs appliquent une version égale et ignorent une version plus ancienne. Idempotente. Un établissement sans paramètres enregistrés est ignoré.
/// </summary>
public sealed class PublishSettingsCommandHandler(
    IAdminEstablishmentSearchReader establishments,
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<PublishSettingsCommand, Result<int>>
{
    private const string RoutingKey = "directory.establishment-settings-changed";

    public async Task<Result<int>> HandleAsync(PublishSettingsCommand command, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var establishment in (await establishments.SearchAsync(string.Empty, int.MaxValue, cancellationToken)).OrderBy(e => e.Id))
        {
            using (contextAccessor.Use(establishment.Id))
            {
                if (await repository.GetCurrentSettingsAsync(establishment.Id, cancellationToken) is not { } settings)
                    continue;

                await outbox.EnqueueAsync(
                    RoutingKey,
                    new EstablishmentSettingsChangedIntegrationEvent
                    {
                        EstablishmentId = establishment.Id,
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
                        OccurredOn = timeProvider.GetUtcNow().UtcDateTime
                    },
                    cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                count++;
            }
        }

        return Result.Success(count);
    }
}
