using System.Globalization;
using Healthy.Payment.Domain;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Payment.Application.Queries;

/// <summary>Lecture des filtres reçus en texte ; une valeur illisible ou une période incohérente donne <c>payment.invalid_query</c>.</summary>
internal static class ListFilters
{
    public static bool TryStatus(string? text, out PaymentStatus? status)
    {
        status = null;
        if (string.IsNullOrEmpty(text))
            return true;
        if (!Wire.TryParseStatus(text, out var parsed))
            return false;
        status = parsed;
        return true;
    }

    public static bool TryGuid(string? text, out Guid? value)
    {
        value = null;
        if (string.IsNullOrEmpty(text))
            return true;
        if (!Guid.TryParse(text, CultureInfo.InvariantCulture, out var parsed))
            return false;
        value = parsed;
        return true;
    }

    public static bool TryPeriod(string? from, string? to, out DateTime? fromUtc, out DateTime? toUtc)
    {
        toUtc = null;
        return TryDate(from, out fromUtc) && TryDate(to, out toUtc) && !(fromUtc > toUtc);
    }

    private static bool TryDate(string? text, out DateTime? value)
    {
        value = null;
        if (string.IsNullOrEmpty(text))
            return true;
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            return false;
        value = parsed.UtcDateTime;
        return true;
    }

    public static (int Page, int PageSize) Paging(int page, int pageSize) =>
        (Math.Max(1, page), pageSize < 1 ? PaginationDefaults.DefaultPageSize : Math.Min(pageSize, PaginationDefaults.MaxPageSize));
}
