using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Persistence;

namespace Healthy.MedicalRecords.Infrastructure.Persistence;

public sealed class MedicalRecordUnitOfWork(MedicalRecordDbContext context) : IUnitOfWork
{
    /// <summary>
    /// Enregistre les changements ; une violation d'unicité PostgreSQL (<c>23505</c>) est traduite en
    /// <see cref="UniqueConstraintViolationException"/>, les autres exceptions remontent telles quelles (D8).
    /// </summary>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesTranslatingUniqueViolationsAsync(cancellationToken);
}
