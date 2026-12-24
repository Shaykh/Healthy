using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Compliance.Infrastructure.Persistence.Repositories;

/// <summary>Implémentation EF Core du repository des consentements ; la RLS (<c>patient_isolation</c>) borne les lignes visibles, l'écriture est validée par l'unité de travail.</summary>
public sealed class ConsentRepository(ComplianceDbContext context) : IConsentRepository
{
    public async Task<Result<Consent>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var consent = await context.Consents.FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null, cancellationToken);
        return consent is null ? Result.Failure<Consent>(Error.NotFound("Consent", id)) : Result.Success(consent);
    }

    public async Task<IReadOnlyList<Consent>> ListByPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.Consents
            .Where(c => c.PatientId == patientId && c.DeletedAt == null)
            .OrderByDescending(c => c.GrantedAt)
            .ToListAsync(cancellationToken);

    public Task<Consent?> GetActiveAsync(Guid patientId, string kind, CancellationToken cancellationToken = default) =>
        context.Consents.FirstOrDefaultAsync(
            c => c.PatientId == patientId && c.Kind == kind && c.RevokedAt == null && c.DeletedAt == null, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPatientIdsWithActiveConsentAsync(string kind, CancellationToken cancellationToken = default) =>
        await context.Database.SqlQuery<Guid>($"SELECT compliance_patients_with_active_consent({kind}) AS \"Value\"").ToListAsync(cancellationToken);

    public async Task AddAsync(Consent consent, CancellationToken cancellationToken = default) =>
        await context.Consents.AddAsync(consent, cancellationToken);
}
