namespace Healthy.Patient.Application.Favorites;

/// <summary>Favori renvoyé au patient (<c>Favorite</c> du contrat) ; <paramref name="Available"/> vaut <see langword="false"/> quand la fiche n'est plus publiée (RG-028).</summary>
public sealed record FavoriteResponse(Guid Id, Guid TargetId, string TargetKind, string DisplayName, bool Available);
