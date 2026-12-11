using System.Globalization;
using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.SupportGetEstablishments;

/// <summary>
/// Nom, type et statut d'établissements par identifiants, pour l'écran Support (<c>supportGetEstablishments</c>, POL-193, RCT-12-21). <paramref name="Ids"/> est la valeur
/// brute du paramètre <c>ids</c> (UUID séparés par des virgules, sérialisation <c>form</c> sans <c>explode</c>).
/// </summary>
public sealed record SupportGetEstablishmentsQuery(string Ids) : IQuery<Result<IReadOnlyList<EstablishmentSummaryResponse>>>
{
    /// <summary>
    /// Découpe la valeur brute en identifiants distincts, dans l'ordre de première apparition (casse et espaces autour des valeurs ignorés).
    /// Renvoie <c>null</c> si la valeur est vide ou si un élément n'est pas un UUID.
    /// </summary>
    public static IReadOnlyList<Guid>? ParseIds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var ids = new List<Guid>();
        foreach (var part in raw.Split(','))
        {
            if (!Guid.TryParse(part.Trim(), CultureInfo.InvariantCulture, out var id))
                return null;
            if (!ids.Contains(id))
                ids.Add(id);
        }

        return ids;
    }
}
