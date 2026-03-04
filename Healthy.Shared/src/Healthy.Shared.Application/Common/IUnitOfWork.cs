namespace Healthy.Shared.Application.Common;

/// <summary>
/// Unit of work: commits the current transaction (e.g. DbContext SaveChanges).
/// Used so that domain events can be written to the outbox in the same transaction as business data.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
