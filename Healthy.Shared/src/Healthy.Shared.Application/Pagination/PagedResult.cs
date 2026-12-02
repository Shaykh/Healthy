namespace Healthy.Shared.Application.Pagination;

/// <summary>
/// Réponse paginée standard des endpoints de liste des API.
/// </summary>
/// <typeparam name="T">Type des éléments.</typeparam>
public sealed record PagedResult<T>
{
    /// <summary>Éléments de la page courante.</summary>
    public IReadOnlyList<T> Items { get; init; } = [];
    /// <summary>Numéro de la page courante (à partir de 1).</summary>
    public int Page { get; init; }
    /// <summary>Nombre maximal d'éléments par page.</summary>
    public int PageSize { get; init; }
    /// <summary>Nombre total d'éléments, toutes pages confondues.</summary>
    public int TotalCount { get; init; }

    /// <summary>
    /// Nombre total de pages (0 si <c>PageSize</c> n'est pas strictement positif ou si <c>TotalCount</c> vaut 0).
    /// </summary>
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>Indique s'il existe une page après la page courante.</summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>Indique s'il existe une page avant la page courante.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>
    /// Crée un résultat paginé.
    /// </summary>
    public static PagedResult<T> Create(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        return new PagedResult<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}
