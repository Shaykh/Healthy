namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Constants for request/correlation ID propagation across gateway and services.
/// </summary>
public static class CorrelationIdConstants
{
    /// <summary>
    /// HTTP header name for the correlation ID (incoming and outgoing).
    /// </summary>
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>
    /// Key used to store the correlation ID in <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/>.
    /// </summary>
    public const string ItemsKey = "CorrelationId";
}
