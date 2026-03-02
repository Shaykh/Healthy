namespace Healthy.Shared.Application.Pagination;

/// <summary>
/// Default values for pagination across APIs.
/// </summary>
public static class PaginationDefaults
{
    /// <summary>
    /// Maximum allowed page size for list endpoints. Use in query validators.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Default page size when not specified.
    /// </summary>
    public const int DefaultPageSize = 20;
}
