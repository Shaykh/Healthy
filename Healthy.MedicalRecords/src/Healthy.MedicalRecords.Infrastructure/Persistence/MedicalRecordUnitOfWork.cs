using Healthy.Shared.Application.Common;

namespace Healthy.MedicalRecords.Infrastructure.Persistence;

public sealed class MedicalRecordUnitOfWork(MedicalRecordDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
