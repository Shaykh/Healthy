using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Implémentation de <see cref="INextAvailabilityGate"/> (D8) : le travail s'exécute dans une transaction de la stratégie de reprise qui verrouille les lignes de <c>NextAvailabilities</c>
/// du praticien (établissement actif, RLS) par <c>SELECT … FOR UPDATE SKIP LOCKED</c>. Si des lignes existent et qu'aucune n'est obtenue, une autre instance les traite : le praticien
/// est ignoré. Sans ligne, le travail s'exécute ; deux instances qui créeraient la même ligne se heurtent à l'index unique (praticien, site) et la seconde est reprise à l'heure suivante.
/// </summary>
internal sealed class NextAvailabilityGate(AppointmentDbContext context) : INextAvailabilityGate
{
    public async Task<bool> TryRunAsync(Guid professionalId, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Une reprise de la stratégie rejoue la transaction entière : l'état suivi d'une tentative précédente ne doit pas survivre.
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var existing = await context.NextAvailabilities.CountAsync(n => n.ProfessionalId == professionalId, cancellationToken);
            if (existing > 0)
            {
                var locked = await context.Database
                    .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "NextAvailabilities" WHERE "ProfessionalId" = {professionalId} FOR UPDATE SKIP LOCKED""")
                    .ToListAsync(cancellationToken);
                if (locked.Count == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return false;
                }
            }

            await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }
}
