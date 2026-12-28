using Healthy.Payment.Application.Ports;
using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Payment.Infrastructure.Persistence;

public sealed class PaymentUnitOfWork(PaymentDbContext context) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);
}

/// <summary>Transaction sérialisée par rendez-vous : verrou consultatif de transaction, libéré à la validation.</summary>
public sealed class PaymentTransactionRunner(PaymentDbContext context) : IPaymentTransactionRunner
{
    private const long Salt = 0x5041594C4F434B; // « PAYLOCK »

    /// <summary>Clé du verrou consultatif d'un rendez-vous ; publique pour que les tests puissent tenir le même verrou.</summary>
    public static long LockKeyOf(Guid appointmentId)
    {
        var bytes = appointmentId.ToByteArray();
        return BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8) ^ Salt;
    }

    public async Task<T> RunAsync<T>(Guid appointmentId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default)
    {
        var key = LockKeyOf(appointmentId);
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(ct);
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", ct);
            var result = await action(ct);
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }
}
