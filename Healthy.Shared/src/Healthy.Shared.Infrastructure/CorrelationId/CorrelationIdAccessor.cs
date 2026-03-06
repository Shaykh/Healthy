using Healthy.Shared.Application.Logging;
using Microsoft.AspNetCore.Http;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Resolves the correlation ID from the current HTTP context.
/// Implements both infrastructure and application logging abstractions.
/// </summary>
public sealed class CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor, ICorrelationIdProvider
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
