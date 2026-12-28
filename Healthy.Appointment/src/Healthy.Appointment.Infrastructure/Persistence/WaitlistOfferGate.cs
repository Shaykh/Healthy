using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Porte transactionnelle de la tâche des offres (D12) : une transaction de la stratégie de reprise englobe le verrouillage <c>SKIP LOCKED</c> et l'enregistrement.</summary>
internal sealed class WaitlistOfferGate(AppointmentDbContext context) : IWaitlistOfferGate
{
    public async Task<int> RunAsync(Func<CancellationToken, Task<int>> work, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Une reprise de la stratégie rejoue la transaction entière : l'état suivi d'une tentative précédente ne doit pas survivre.
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var processed = await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return processed;
        });
    }

    public async Task UseEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is null)
            return;

        // Portée limitée à la transaction (troisième argument) : rien ne subsiste sur la connexion rendue au pool.
        var establishment = establishmentId.ToString();
        await context.Database.ExecuteSqlAsync($"SELECT set_config('app.establishment_id', {establishment}, true)", cancellationToken);
    }
}
