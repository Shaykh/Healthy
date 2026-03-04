using Healthy.Shared.Application.Common;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Unit of work that commits the PatientDbContext. Used so command handlers commit
/// after dispatching domain events (and outbox writes) in a single transaction.
/// </summary>
public sealed class PatientUnitOfWork(PatientDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
