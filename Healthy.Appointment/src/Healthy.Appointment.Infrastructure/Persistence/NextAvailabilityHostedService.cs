using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Tâche de fond de recalcul des prochaines disponibilités (D8) : exécution horaire (<see cref="Interval"/>). Les valeurs deviennent fausses avec le temps (créneau passé, entrée dans le
/// délai minimal, créneau qui entre dans l'horizon) sans qu'aucun événement ne l'annonce : la tâche recalcule donc chaque couple (établissement, praticien) qui a des plages. Chaque couple est
/// traité dans sa propre portée de services, sous le contexte de son établissement (RLS), dans une transaction qui verrouille ses lignes (<c>FOR UPDATE SKIP LOCKED</c>) ; l'événement
/// <c>appointment.slots-changed</c> n'est publié que si la valeur change. L'horloge est injectée ; <see cref="RunOnceAsync"/> est appelable directement (tests, rejeu manuel).
/// </summary>
public sealed class NextAvailabilityHostedService(
    IServiceScopeFactory scopeFactory,
    IEstablishmentContextAccessor contextAccessor,
    TimeProvider timeProvider,
    ILogger<NextAvailabilityHostedService> logger) : BackgroundService
{
    /// <summary>Période d'exécution.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Next availability refresh failed; it will be retried at the next period.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Recalcule tous les couples (établissement, praticien) ; renvoie le nombre de couples traités par cette instance.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<(Guid EstablishmentId, Guid ProfessionalId)> pairs;
        using (var scope = scopeFactory.CreateScope())
            pairs = await scope.ServiceProvider.GetRequiredService<IProfessionalWindowsReader>().ListProfessionalEstablishmentsAsync(cancellationToken);

        var processed = 0;
        foreach (var (establishmentId, professionalId) in pairs)
        {
            // Le contexte est posé avant la résolution du DbContext : la RLS lit app.establishment_id à l'ouverture de la connexion.
            using var context = contextAccessor.Use(establishmentId);
            using var scope = scopeFactory.CreateScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<NextAvailabilityRefresher>().RefreshAsync(professionalId, cancellationToken))
                    processed++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Un praticien en échec ne bloque pas les suivants ; il sera repris à la prochaine exécution.
                logger.LogError(exception, "Next availability refresh of professional {ProfessionalId} in establishment {EstablishmentId} failed.", professionalId, establishmentId);
            }
        }

        return processed;
    }
}
