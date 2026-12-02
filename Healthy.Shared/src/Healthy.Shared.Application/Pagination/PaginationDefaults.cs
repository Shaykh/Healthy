namespace Healthy.Shared.Application.Pagination;

/// <summary>
/// Valeurs par défaut de la pagination, communes aux API.
/// </summary>
public static class PaginationDefaults
{
    /// <summary>
    /// Taille de page maximale autorisée pour les endpoints de liste. À utiliser dans les validateurs de requêtes.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Taille de page par défaut lorsqu'elle n'est pas précisée.
    /// </summary>
    public const int DefaultPageSize = 20;
}
