using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Web;

/// <summary>
/// Maps domain <see cref="Error"/> to HTTP status codes and RFC 7807 ProblemDetails for consistent API error responses.
/// Use in API controllers: <c>return result.Error.ToObjectResult();</c>
/// Same shape as global exception middleware so clients always receive application/problem+json.
/// </summary>
public static class ErrorResultExtensions
{
    /// <summary>
    /// Returns an <see cref="ObjectResult"/> with status code and RFC 7807 <see cref="ProblemDetails"/> body.
    /// NotFound → 404, Conflict/Duplicate → 409, Validation/InvalidOperation → 400, Internal/other → 500.
    /// Domain <c>code</c> is in <see cref="ProblemDetails.Extensions"/>["code"]; <see cref="ProblemDetails.Detail"/> is the error message.
    /// </summary>
    public static ObjectResult ToObjectResult(this Error error)
    {
        var statusCode = error.Code switch
        {
            "NotFound" => 404,
            "Conflict" => 409,
            "Duplicate" => 409,
            "Validation" => 400,
            "InvalidOperation" => 400,
            "Internal" => 500,
            _ => 500
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = GetTitle(statusCode),
            Detail = error.Message
        };
        problemDetails.Extensions["code"] = error.Code;

        var result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        404 => "Not Found",
        409 => "Conflict",
        500 => "Internal Server Error",
        _ => "Error"
    };
}
