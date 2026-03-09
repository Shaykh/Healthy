using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Web;

/// <summary>
/// Maps domain <see cref="Error"/> to HTTP status codes and response body for consistent API error responses.
/// Use in API controllers: <c>return result.Error.ToObjectResult();</c>
/// </summary>
public static class ErrorResultExtensions
{
    /// <summary>
    /// Returns an <see cref="ObjectResult"/> with status code and body <c>{ Code, Message }</c> for the given error.
    /// NotFound → 404, Conflict → 409, Validation/InvalidOperation → 400, Internal/other → 500.
    /// </summary>
    public static ObjectResult ToObjectResult(this Error error)
    {
        var statusCode = error.Code switch
        {
            "NotFound" => 404,
            "Conflict" => 409,
            "Validation" => 400,
            "InvalidOperation" => 400,
            "Internal" => 500,
            _ => 500
        };
        return new ObjectResult(new { error.Code, error.Message }) { StatusCode = statusCode };
    }
}
