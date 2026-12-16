using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Implémentation de <see cref="IDueAccountDeletions"/> (D10) : la ligne du patient est verrouillée par <c>SELECT … FOR UPDATE SKIP LOCKED</c> dans la transaction du traitement ;
/// une seconde instance qui tente le même patient ne trouve pas la ligne et passe au suivant.
/// </summary>
public sealed class DueAccountDeletions(PatientDbContext context, IPatientSystemAccess systemAccess) : IDueAccountDeletions
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListDueAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default)
    {
        // Liste sans contexte patient : accès système borné à cette lecture (motif nommé, RLS de Patients) ; chaque patient est ensuite traité sous son propre contexte.
        using var systemScope = systemAccess.Begin(PatientSystemReason.AccountDeletionTask);
        return await context.Patients
            .Where(p => p.Status == PatientStatus.DeletionPending && p.DeletionEffectiveAt <= now)
            .OrderBy(p => p.DeletionEffectiveAt)
            .Select(p => p.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryProcessAsync(Guid patientId, DateTime now, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Une reprise de la stratégie rejoue la transaction entière : l'état suivi d'une tentative précédente ne doit pas survivre.
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var status = nameof(PatientStatus.DeletionPending);
            var locked = await context.Database
                .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Patients" WHERE "Id" = {patientId} AND "Status" = {status} AND "DeletionEffectiveAt" <= {now} FOR UPDATE SKIP LOCKED""")
                .ToListAsync(cancellationToken);
            if (locked.Count == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }
}
