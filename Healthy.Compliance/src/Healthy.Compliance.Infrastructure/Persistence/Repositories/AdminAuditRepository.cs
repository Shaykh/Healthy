using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Compliance.Infrastructure.Persistence.Configurations;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Compliance.Infrastructure.Persistence.Repositories;

/// <summary>Journal d'audit en ajout seul : la ligne est validée aussitôt ; un doublon d'événement d'origine donne <c>Duplicate</c>.</summary>
public sealed class AdminAuditRepository(ComplianceDbContext context) : IAdminAuditRepository
{
    public void Stage(AdminAuditEntry entry) => context.AdminAuditLog.Add(entry);

    public async Task<Result> AppendAsync(AdminAuditEntry entry, CancellationToken cancellationToken = default)
    {
        try
        {
            await context.AdminAuditLog.AddAsync(entry, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (UniqueViolationTranslation.TryTranslate(ex)?.ConstraintName == AdminAuditEntryConfiguration.SourceEventIndexName)
        {
            context.Entry(entry).State = EntityState.Detached;
            return Result.Failure(Error.Duplicate("An audit entry already exists for this event."));
        }
        catch (Exception ex)
        {
            return Result.Failure(Error.Internal($"Error appending the audit entry: {ex.Message}"));
        }
    }
}
