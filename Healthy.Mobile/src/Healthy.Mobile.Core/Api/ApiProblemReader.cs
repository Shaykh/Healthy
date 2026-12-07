using System.Net;
using System.Text.Json;

namespace Healthy.Mobile.Core.Api;

/// <summary>Lit une réponse d'erreur HTTP en <see cref="ApiProblem"/> (application/problem+json, ou erreur générique déduite du statut).</summary>
public static class ApiProblemReader
{
    /// <summary>Code générique d'une réponse sans problem+json exploitable, déduit du statut HTTP.</summary>
    public static string GenericCodeFor(int status) => status switch
    {
        (int)HttpStatusCode.BadRequest => "common.validation",
        (int)HttpStatusCode.Unauthorized => "auth.unauthenticated",
        (int)HttpStatusCode.Forbidden => "auth.forbidden",
        (int)HttpStatusCode.NotFound => "common.route_not_found",
        (int)HttpStatusCode.MethodNotAllowed => "common.method_not_allowed",
        (int)HttpStatusCode.Conflict => "common.conflict",
        (int)HttpStatusCode.BadGateway => "gateway.upstream_unavailable",
        (int)HttpStatusCode.GatewayTimeout => "gateway.upstream_timeout",
        >= 500 => "common.internal",
        _ => "common.unknown",
    };

    /// <summary>Lit le corps de la réponse ; ne lève jamais d'exception de désérialisation (un corps illisible donne l'erreur générique du statut).</summary>
    public static async Task<ApiProblem> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(response);
        var status = (int)response.StatusCode;
        var mediaType = response.Content?.Headers.ContentType?.MediaType;
        if (response.Content is null || mediaType is null || !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            return Generic(status);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return Parse(body, status);
    }

    /// <summary>Lit un corps problem+json ; le statut de la réponse sert quand le corps n'en porte pas.</summary>
    public static ApiProblem Parse(string body, int status)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Generic(status);
            }

            var code = Text(root, "code");
            var detail = Text(root, "detail");
            if (string.IsNullOrWhiteSpace(code))
            {
                return Generic(status) with { Detail = detail, Title = Text(root, "title"), CorrelationId = Text(root, "correlationId") };
            }

            return new ApiProblem
            {
                Status = root.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt32(out var parsed) ? parsed : status,
                Code = code,
                Category = Text(root, "category"),
                Title = Text(root, "title"),
                Detail = detail,
                CorrelationId = Text(root, "correlationId"),
                Errors = Errors(root),
            };
        }
        catch (JsonException)
        {
            return Generic(status);
        }
    }

    private static ApiProblem Generic(int status) => new() { Status = status, Code = GenericCodeFor(status) };

    private static string? Text(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Dictionary<string, string[]> Errors(JsonElement root)
    {
        var errors = new Dictionary<string, string[]>();
        if (root.TryGetProperty("errors", out var element) && element.ValueKind == JsonValueKind.Object)
        {
            foreach (var field in element.EnumerateObject())
            {
                errors[field.Name] = field.Value.ValueKind == JsonValueKind.Array
                    ? field.Value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray()
                    : [];
            }
        }

        return errors;
    }
}
