using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Deletion;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Tâche de fond de suppression des comptes échus (D10) : exécution horaire (<see cref="Interval"/>) ; chaque patient est traité dans sa propre portée de services, sous son contexte
/// (<c>app.patient_id</c>, RLS), dans une transaction qui verrouille sa ligne (<c>FOR UPDATE SKIP LOCKED</c>) : avec plusieurs instances, une seule exécute la suppression d'un patient.
/// L'horloge est injectée (<see cref="TimeProvider"/>) ; <see cref="RunOnceAsync"/> est appelable directement (tests, rejeu manuel).
/// </summary>
public sealed class AccountDeletionHostedService(
    IServiceScopeFactory scopeFactory,
    IEstablishmentContextAccessor contextAccessor,
    TimeProvider timeProvider,
    ILogger<AccountDeletionHostedService> logger) : BackgroundService
{
    /// <summary>Période d'exécution.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private const int BatchSize = 50;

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
                logger.LogError(exception, "Account deletion run failed; it will be retried at the next period.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Traite une fournée de comptes échus ; renvoie le nombre de comptes supprimés par cette instance.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> due;
        using (var scope = scopeFactory.CreateScope())
            due = await scope.ServiceProvider.GetRequiredService<IDueAccountDeletions>().ListDueAsync(timeProvider.GetUtcNow().UtcDateTime, BatchSize, cancellationToken);

        var deleted = 0;
        foreach (var patientId in due)
        {
            // Le contexte est posé avant la résolution du DbContext : la RLS lit app.patient_id à l'ouverture de la connexion.
            using var context = contextAccessor.Use(null, patientId);
            using var scope = scopeFactory.CreateScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<AccountDeletionProcessor>().ProcessAsync(patientId, cancellationToken))
                    deleted++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Un compte en échec ne bloque pas les suivants ; il sera repris à la prochaine exécution.
                logger.LogError(exception, "Deletion of patient account {PatientId} failed.", patientId);
            }
        }

        return deleted;
    }
}
