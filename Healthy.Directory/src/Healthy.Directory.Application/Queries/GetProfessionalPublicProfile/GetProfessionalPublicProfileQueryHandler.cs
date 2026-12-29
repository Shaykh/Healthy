using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Options;

namespace Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;

/// <summary>
/// Fiche publique d'un praticien (US-023, RG-025, RG-026) lue dans la projection : identité publique, lieux de chaque établissement publié, actes avec durée, tarif,
/// acompte et prise en charge CMU, tarif « à partir de » (acte le plus bas). Un praticien sans ligne de recherche n'est pas publié : <c>directory.not_found</c>.
/// </summary>
public sealed class GetProfessionalPublicProfileQueryHandler(IDirectorySearchReader reader, IOptions<OnlinePaymentOptions> onlinePayment)
    : IQueryHandler<GetProfessionalPublicProfileQuery, Result<ProfessionalPublicProfileResponse>>
{
    public async Task<Result<ProfessionalPublicProfileResponse>> HandleAsync(GetProfessionalPublicProfileQuery query, CancellationToken cancellationToken)
    {
        var data = await reader.GetProfessionalAsync(query.ProfessionalId, cancellationToken);
        if (data is null)
            return Result.Failure<ProfessionalPublicProfileResponse>(DirectoryErrors.PublicProfileNotFound(query.ProfessionalId));

        var acts = data.Acts
            .OrderBy(a => a.FeeXof).ThenBy(a => a.Label, StringComparer.Ordinal)
            .Select(a => new PublicActResponse(a.ActId, a.EstablishmentId, a.Label, a.DurationMinutes, a.FeeXof, a.DepositXof, a.CmuCovered, a.OnlineBooking))
            .ToList();
        var first = data.Entries[0];
        return Result.Success(new ProfessionalPublicProfileResponse(
            data.Profile.ProfessionalId,
            data.Profile.DisplayName,
            data.Profile.Profession,
            data.Profile.SpecialtyCodes,
            data.Profile.Gender,
            data.Profile.Bio,
            first.Verified,
            data.Entries.Select(e => e.ToPublicSite()).ToList(),
            acts,
            acts.Count == 0 ? null : acts.Min(a => a.FeeXof),
            PublicPaymentMeans.Of(
                data.Entries.SelectMany(e => e.PaymentMeans), onlinePayment.Value.OnlinePaymentEnabled && data.Acts.Any(a => a.OnlineBooking && a.FeeXof > 0))));
    }
}
