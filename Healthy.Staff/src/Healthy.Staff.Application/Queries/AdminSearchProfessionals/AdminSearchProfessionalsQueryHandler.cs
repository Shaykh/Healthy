using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.AdminSearchProfessionals;

/// <summary>
/// Retrouve les professionnels dont le prénom, le nom, « prénom nom » ou l'e-mail contient le texte (R1), quel que soit leur statut de vérification.
/// Une recherche n'est pas une consultation de dossier : aucune entrée au journal d'audit (R3, D14). Une liste vide n'est pas une erreur.
/// </summary>
public sealed class AdminSearchProfessionalsQueryHandler(IProfessionalRepository professionals)
    : IQueryHandler<AdminSearchProfessionalsQuery, Result<IReadOnlyList<AdminProfessionalSummaryResponse>>>
{
    /// <summary>Nombre maximal de résultats.</summary>
    public const int Limit = 20;

    public async Task<Result<IReadOnlyList<AdminProfessionalSummaryResponse>>> HandleAsync(AdminSearchProfessionalsQuery query, CancellationToken cancellationToken)
    {
        var found = await professionals.SearchAsync(query.Term.Trim().ToLowerInvariant(), Limit, cancellationToken);
        return Result.Success<IReadOnlyList<AdminProfessionalSummaryResponse>>(
            found.Select(p => new AdminProfessionalSummaryResponse(p.Id, p.FirstName, p.LastName, p.Email, p.Profession, p.Status.ToCode())).ToList());
    }
}
