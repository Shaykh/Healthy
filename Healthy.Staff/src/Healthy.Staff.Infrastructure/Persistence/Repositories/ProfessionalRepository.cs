using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Staff.Infrastructure.Persistence.Repositories;

/// <summary>Dépôt EF Core des professionnels, de leurs justificatifs projetés et des référentiels projetés.</summary>
public sealed class ProfessionalRepository(StaffDbContext context) : IProfessionalRepository
{
    public Task<Professional?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Professionals.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Professional?> GetByKeycloakUserIdAsync(string keycloakUserId, CancellationToken cancellationToken = default) =>
        context.Professionals.FirstOrDefaultAsync(p => p.KeycloakUserId == keycloakUserId, cancellationToken);

    public async Task<IReadOnlyList<Professional>> FindByEmailAsync(string normalisedEmail, CancellationToken cancellationToken = default) =>
        await context.Professionals.AsNoTracking().Where(p => p.Email == normalisedEmail).OrderBy(p => p.RegisteredAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Professional>> ListAllAsync(CancellationToken cancellationToken = default) =>
        await context.Professionals.AsNoTracking().OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Professional>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default)
    {
        // Les jokers de LIKE saisis par l'utilisateur sont neutralisés (échappement par « \ ») : le texte est toujours recherché tel quel.
        var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        return await context.Professionals.AsNoTracking()
            .Where(p => EF.Functions.ILike(p.FirstName, pattern, "\\")
                || EF.Functions.ILike(p.LastName, pattern, "\\")
                || EF.Functions.ILike(p.FirstName + " " + p.LastName, pattern, "\\")
                || EF.Functions.ILike(p.Email, pattern, "\\"))
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Professional professional, CancellationToken cancellationToken = default) =>
        await context.Professionals.AddAsync(professional, cancellationToken);

    public async Task<(IReadOnlyList<Professional> Items, int TotalCount)> ListPendingAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Professionals.AsNoTracking().Where(p => p.Status == VerificationStatus.Pending);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(p => p.SubmittedAt).ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ProfessionalDocument>> GetDocumentsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.ProfessionalDocuments.AsNoTracking().Where(d => d.ProfessionalId == professionalId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProfessionalDocument>> GetDocumentsAsync(IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken = default) =>
        await context.ProfessionalDocuments.AsNoTracking().Where(d => professionalIds.Contains(d.ProfessionalId)).ToListAsync(cancellationToken);

    public async Task<bool> AddDocumentIfAbsentAsync(ProfessionalDocument document, CancellationToken cancellationToken = default)
    {
        if (await context.ProfessionalDocuments.AnyAsync(d => d.Id == document.Id, cancellationToken))
            return false;

        await context.ProfessionalDocuments.AddAsync(document, cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<ReferentialProjection>> GetReferentialsAsync(string kind, IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default) =>
        await context.ReferentialProjections.Where(r => r.Kind == kind && codes.Contains(r.Code)).ToListAsync(cancellationToken);

    public async Task AddReferentialAsync(ReferentialProjection entry, CancellationToken cancellationToken = default) =>
        await context.ReferentialProjections.AddAsync(entry, cancellationToken);
}
