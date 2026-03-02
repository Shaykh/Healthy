using Microsoft.AspNetCore.Http;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Resolves the correlation ID from the current HTTP context.
/// </summary>
public sealed class CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor
{
    /// <inheritdoc />
    public string? GetCorrelationId()
    {
        var context = httpContextAccessor.HttpContext;
        if (context?.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) == true && value is string id)
            return id;
        return null;
    }
}
