namespace Healthy.Staff.Domain;

/// <summary>Genre d'un professionnel : liste fermée (itération 14) alignée sur le filtre <c>gender</c> de la recherche de l'annuaire. Non renseigné : <see langword="null"/>.</summary>
public static class Genders
{
    /// <summary>Féminin.</summary>
    public const string Female = "female";

    /// <summary>Masculin.</summary>
    public const string Male = "male";

    /// <summary>Valeurs acceptées.</summary>
    public static IReadOnlyList<string> All { get; } = [Female, Male];

    /// <summary>Valeur normalisée (espaces retirés, minuscules) ; <see langword="null"/> pour une valeur vide.</summary>
    public static string? Normalise(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    /// <summary>Vrai pour une valeur non renseignée ou appartenant à la liste fermée (valeur déjà normalisée).</summary>
    public static bool IsValid(string? normalised) => normalised is null || normalised is Female or Male;
}
