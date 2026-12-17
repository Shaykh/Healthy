using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Favorites;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.ListMyFavorites;

/// <summary>Favoris du patient connecté (<c>listMyFavorites</c>, POL-120, <c>self</c>).</summary>
public sealed record ListMyFavoritesQuery : IQuery<Result<IReadOnlyList<FavoriteResponse>>>;

/// <summary>Validateur de <see cref="ListMyFavoritesQuery"/> (aucun paramètre).</summary>
public sealed class ListMyFavoritesQueryValidator : AbstractValidator<ListMyFavoritesQuery>;

/// <summary>Liste vide pour un patient sans profil ou sans favori ; un favori dont la fiche n'est plus publiée est renvoyé avec <c>available</c> à <see langword="false"/> (RG-028).</summary>
public sealed class ListMyFavoritesQueryHandler(
    CurrentPatientResolver resolver,
    IFavoriteRepository favorites,
    IEstablishmentContextAccessor contextAccessor) : IQueryHandler<ListMyFavoritesQuery, Result<IReadOnlyList<FavoriteResponse>>>
{
    public async Task<Result<IReadOnlyList<FavoriteResponse>>> HandleAsync(ListMyFavoritesQuery query, CancellationToken cancellationToken)
    {
        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Success<IReadOnlyList<FavoriteResponse>>([]);

        using (contextAccessor.Use(null, caller.Id))
        {
            var views = await favorites.ListAsync(caller.Id, cancellationToken);
            return Result.Success<IReadOnlyList<FavoriteResponse>>(views.Select(v => new FavoriteResponse(v.Id, v.TargetId, v.TargetKind, v.DisplayName, v.Available)).ToList());
        }
    }
}
