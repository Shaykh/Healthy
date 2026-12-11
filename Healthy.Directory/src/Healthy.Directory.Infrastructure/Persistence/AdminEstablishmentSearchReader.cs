using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>Recherche des établissements par nom (RCT-12-20) et lecture par identifiants (RCT-12-21) dans la vue <c>admin_establishment_search</c> (contexte système, extension de D3).</summary>
internal sealed class AdminEstablishmentSearchReader(DirectorySystemDbContext context) : IAdminEstablishmentSearchReader
{
    public async Task<IReadOnlyList<EstablishmentSummaryResponse>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default)
    {
        // Les jokers de LIKE saisis par l'utilisateur sont neutralisés (échappement par « \ ») : le texte est toujours recherché tel quel.
        var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var rows = await context.AdminEstablishmentSearch
            .Where(r => EF.Functions.ILike(r.Name, pattern, "\\"))
            .OrderBy(r => r.Name)
            .ThenBy(r => r.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(r => new EstablishmentSummaryResponse(r.Id, r.Name, r.Kind, r.Status)).ToList();
    }
    public async Task<IReadOnlyList<EstablishmentSummaryResponse>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var rows = await context.AdminEstablishmentSearch
            .Where(r => ids.Contains(r.Id))
            .OrderBy(r => r.Name)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return rows.Select(r => new EstablishmentSummaryResponse(r.Id, r.Name, r.Kind, r.Status)).ToList();
    }
}
