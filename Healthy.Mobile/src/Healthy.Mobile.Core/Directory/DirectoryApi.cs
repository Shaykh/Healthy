using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Api.V1.DirectoryNamespace.Search;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Serialization;

namespace Healthy.Mobile.Core.Directory;

/// <summary>
/// Adaptateur de <see cref="IDirectoryApi"/> sur le client d'API généré (Kiota). L'ajout d'un favori porte un <c>Idempotency-Key</c> (UUID) ;
/// une erreur du serveur (problem+json) ou du réseau est rendue en <see cref="ApiResult"/>.
/// </summary>
public sealed class DirectoryApi : IDirectoryApi
{
    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public DirectoryApi(HealthyApiClient client)
    {
        _client = client;
    }

    /// <inheritdoc />
    public Task<ApiResult<DirectorySearchPage>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var page = await _client.Api.V1.Directory.Search.GetAsync(configuration => Apply(configuration.QueryParameters, criteria), cancellationToken);
            return new DirectorySearchPage(
                (page?.Items ?? []).Select(ToModel).ToList(),
                page?.TotalCount ?? 0,
                page?.Page ?? criteria.Page,
                page?.PageSize ?? SearchCriteria.DefaultPageSize);
        });

    /// <inheritdoc />
    public Task<ApiResult<ProfessionalProfileModel>> GetProfessionalAsync(Guid id, CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var profile = await _client.Api.V1.Directory.Professionals[id].GetAsync(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Empty professional profile.");
            return new ProfessionalProfileModel(
                profile.Id ?? id,
                profile.DisplayName ?? string.Empty,
                profile.Profession,
                profile.Gender,
                profile.Bio,
                profile.Verified ?? false,
                profile.FeeMinXof,
                profile.Specialties ?? [],
                (profile.Acts ?? []).Select(a => new ActModel(a.Id ?? Guid.Empty, a.Label ?? string.Empty, a.DurationMinutes, a.FeeXof, a.DepositXof, a.CmuCovered ?? false, a.OnlineBooking ?? false)).ToList(),
                (profile.PracticeSites ?? []).Select(ToModel).ToList(),
                profile.AcceptedPaymentMeans ?? []);
        });

    /// <inheritdoc />
    public Task<ApiResult<EstablishmentProfileModel>> GetEstablishmentAsync(Guid id, CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var profile = await _client.Api.V1.Directory.Establishments[id].GetAsync(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Empty establishment profile.");
            return new EstablishmentProfileModel(
                profile.Id ?? id,
                profile.Name ?? string.Empty,
                profile.Kind,
                profile.Verified ?? false,
                profile.AcceptsCmu ?? false,
                profile.Services ?? [],
                (profile.Sites ?? []).Select(ToModel).ToList(),
                (profile.Practitioners ?? []).Select(p => new PractitionerSummaryModel(p.Id ?? Guid.Empty, p.DisplayName ?? string.Empty, p.Specialties ?? [], p.Verified ?? false)).ToList(),
                profile.AcceptedPaymentMeans ?? []);
        });

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<ReferentialEntry>>> ListReferentialAsync(string kind, CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<ReferentialEntry>>(async () =>
            (await _client.Api.V1.Directory.Referentials[kind].GetAsync(cancellationToken: cancellationToken) ?? [])
                .Where(i => !string.IsNullOrEmpty(i.Code)).Select(i => new ReferentialEntry(i.Code!, i.Label ?? i.Code!)).ToList());

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<FavoriteModel>>> ListFavoritesAsync(CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<FavoriteModel>>(async () =>
            (await _client.Api.V1.Patients.Me.Favorites.GetAsync(cancellationToken: cancellationToken) ?? []).Select(ToModel).ToList());

    /// <inheritdoc />
    public Task<ApiResult<FavoriteModel>> AddFavoriteAsync(string targetKind, Guid targetId, CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var input = new FavoriteInput
            {
                TargetKind = targetKind == DirectoryKinds.Establishment ? FavoriteInput_targetKind.Establishment : FavoriteInput_targetKind.Professional,
                TargetId = targetId,
            };
            var favorite = await _client.Api.V1.Patients.Me.Favorites.PostAsync(input, Idempotent, cancellationToken)
                ?? throw new InvalidOperationException("Empty favorite.");
            return ToModel(favorite);
        });

    /// <inheritdoc />
    public async Task<ApiResult> RemoveFavoriteAsync(Guid favoriteId, CancellationToken cancellationToken = default)
    {
        var result = await CallAsync(async () =>
        {
            await _client.Api.V1.Patients.Me.Favorites[favoriteId].DeleteAsync(cancellationToken: cancellationToken);
            return true;
        });
        return result.IsSuccess ? ApiResult.Success() : ApiResult.Failure(result.Problem!);
    }

    /// <inheritdoc />
    public Task<ApiResult<CoverageCatalogModel>> GetCoverageCatalogAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var catalog = await _client.Api.V1.Coverage.Catalog.GetAsync(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Empty coverage catalog.");
            return new CoverageCatalogModel(
                catalog.Source,
                catalog.ReferenceDate is { } date ? new DateOnly(date.Year, date.Month, date.Day) : null,
                catalog.UpdatedAt,
                (catalog.CoveredServices ?? []).Select(s => new CoveredServiceModel(s.Code ?? string.Empty, s.Label ?? string.Empty, s.PatientShareRate)).ToList(),
                (catalog.ConventionedEstablishmentIds ?? []).Where(id => id.HasValue).Select(id => id!.Value).ToList());
        });

    private static void Apply(SearchRequestBuilder.SearchRequestBuilderGetQueryParameters query, SearchCriteria criteria)
    {
        query.Q = criteria.Query;
        query.Specialty = criteria.Specialty;
        query.Commune = criteria.Commune;
        if (criteria.Position is { } position)
        {
            // La position et le rayon vont ensemble (RG-022) : le rayon n'est envoyé qu'avec une position.
            query.Lat = position.Latitude;
            query.Lon = position.Longitude;
            query.RadiusKm = criteria.RadiusKm;
        }

        query.AcceptsCmu = criteria.AcceptsCmu ? true : null;
        query.MaxFeeXof = criteria.MaxFeeXof;
        query.Mode = criteria.Mode switch
        {
            "in_person" => GetModeQueryParameterType.In_person,
            "teleconsultation" => GetModeQueryParameterType.Teleconsultation,
            "home_visit" => GetModeQueryParameterType.Home_visit,
            _ => null,
        };
        query.Gender = criteria.Gender switch
        {
            "female" => GetGenderQueryParameterType.Female,
            "male" => GetGenderQueryParameterType.Male,
            _ => null,
        };
        query.Sort = criteria.Sort switch
        {
            "availability" => GetSortQueryParameterType.Availability,
            "distance" => GetSortQueryParameterType.Distance,
            "fee" => GetSortQueryParameterType.Fee,
            _ => null,
        };
        query.Page = criteria.Page;
        query.PageSize = SearchCriteria.DefaultPageSize;
        query.Fields = criteria.Fields;
    }

    private static DirectoryEntryModel ToModel(DirectoryEntry entry) => new(
        entry.Kind == DirectoryEntry_kind.Establishment ? DirectoryKinds.Establishment : DirectoryKinds.Professional,
        entry.Id ?? Guid.Empty,
        entry.SiteId,
        entry.DisplayName ?? string.Empty,
        entry.Specialties ?? [],
        entry.Commune,
        entry.Neighbourhood,
        entry.Landmark,
        entry.DistanceMeters,
        entry.FeeMinXof,
        entry.AcceptsCmu ?? false,
        entry.Verified ?? false,
        entry.Location is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPosition(latitude, longitude) : null);

    private static SiteModel ToModel(PublicSite site) => new(
        site.Id ?? Guid.Empty,
        site.EstablishmentId,
        site.EstablishmentName,
        site.Name ?? string.Empty,
        site.Commune,
        site.Neighbourhood,
        site.AddressLine,
        site.Landmark,
        site.Location is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPosition(latitude, longitude) : null,
        OpeningHoursText(site.OpeningHours));

    /// <summary>Horaires « tels que saisis » (objet libre du contrat) : une ligne <c>clé : valeur</c> par entrée.</summary>
    private static string? OpeningHoursText(PublicSite_openingHours? hours)
    {
        if (hours?.AdditionalData is not { Count: > 0 } data)
        {
            return null;
        }

        return string.Join("; ", data.Select(pair => $"{pair.Key} : {Describe(pair.Value)}"));
    }

    private static string Describe(object? value) => value switch
    {
        UntypedString text => text.GetValue() ?? string.Empty,
        UntypedNode node => node.ToString() ?? string.Empty,
        null => string.Empty,
        _ => value.ToString() ?? string.Empty,
    };

    private static FavoriteModel ToModel(Favorite favorite) => new(
        favorite.Id ?? Guid.Empty,
        favorite.TargetKind ?? DirectoryKinds.Professional,
        favorite.TargetId ?? Guid.Empty,
        favorite.DisplayName ?? string.Empty,
        favorite.Available ?? false);

    private static void Idempotent(RequestConfiguration<DefaultQueryParameters> configuration) =>
        configuration.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

    private static async Task<ApiResult<T>> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return ApiResult<T>.Success(await call());
        }
        catch (Problem problem)
        {
            return ApiResult<T>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }
}
