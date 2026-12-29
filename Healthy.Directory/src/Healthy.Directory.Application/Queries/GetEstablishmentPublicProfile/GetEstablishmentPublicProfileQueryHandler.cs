using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Options;

namespace Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;

/// <summary>
/// Fiche publique d'un établissement (US-024, RG-026) lue dans la projection : sites (position, point de repère, horaires), moyens de paiement des paramètres, mention
/// « conventionné CMU » et praticiens publiés. Un établissement sans ligne de recherche n'est pas publié : <c>directory.not_found</c>.
/// </summary>
public sealed class GetEstablishmentPublicProfileQueryHandler(IDirectorySearchReader reader, IOptions<OnlinePaymentOptions> onlinePayment)
    : IQueryHandler<GetEstablishmentPublicProfileQuery, Result<EstablishmentPublicProfileResponse>>
{
    public async Task<Result<EstablishmentPublicProfileResponse>> HandleAsync(GetEstablishmentPublicProfileQuery query, CancellationToken cancellationToken)
    {
        var data = await reader.GetEstablishmentAsync(query.EstablishmentId, cancellationToken);
        if (data is null)
            return Result.Failure<EstablishmentPublicProfileResponse>(DirectoryErrors.PublicProfileNotFound(query.EstablishmentId));

        var first = data.Entries[0];
        var practitioners = data.PractitionerEntries
            .GroupBy(e => e.TargetId)
            .Select(g => new PublicPractitionerSummaryResponse(g.Key, g.First().DisplayName, g.First().SpecialtyCodes, g.First().Verified))
            .OrderBy(p => p.DisplayName, StringComparer.Ordinal).ThenBy(p => p.Id)
            .ToList();
        return Result.Success(new EstablishmentPublicProfileResponse(
            first.TargetId,
            first.DisplayName,
            first.EstablishmentKind,
            first.Verified,
            data.Entries.Select(e => e.ToPublicSite()).ToList(),
            first.SpecialtyCodes,
            first.AcceptsCmu,
            PublicPaymentMeans.Of(first.PaymentMeans, onlinePayment.Value.OnlinePaymentEnabled && data.PractitionerEntries.Any(e => e.FeeMinXof > 0)),
            practitioners));
    }
}
