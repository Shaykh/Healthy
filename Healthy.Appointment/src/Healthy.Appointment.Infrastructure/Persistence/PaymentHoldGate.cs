using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Porte transactionnelle du paiement (D4, D9) : transaction de la stratégie de reprise et verrou de ligne <c>FOR UPDATE</c> sur le rendez-vous.</summary>
internal sealed class PaymentHoldGate(AppointmentDbContext context) : IPaymentHoldGate
{
    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Une reprise de la stratégie rejoue la transaction entière : l'état suivi d'une tentative précédente ne doit pas survivre.
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var result = await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    public async Task LockAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        await context.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Appointments" WHERE "Id" = {appointmentId} FOR UPDATE""", cancellationToken);

    public async Task<bool> TryLockExpiredHoldAsync(Guid appointmentId, DateTime now, CancellationToken cancellationToken = default) =>
        (await context.Database
            .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Appointments" WHERE "Id" = {appointmentId} AND "Status" = 'pending_payment' AND "HoldExpiresAt" <= {now} FOR UPDATE SKIP LOCKED""")
            .ToListAsync(cancellationToken)).Count == 1;
}
