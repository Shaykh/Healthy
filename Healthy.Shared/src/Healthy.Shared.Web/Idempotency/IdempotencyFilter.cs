using System.Security.Claims;
using System.Security.Cryptography;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Web.Idempotency;

/// <summary>
/// Filtre d'idempotence des actions annotées <see cref="IdempotentAttribute"/> (D8). Exige l'en-tête <c>Idempotency-Key</c> (UUID), réserve la clé
/// <c>idem:&lt;sub&gt;:&lt;établissement ou none&gt;:&lt;méthode&gt;:&lt;SHA-256 hexadécimal du chemin et de la chaîne de requête&gt;:&lt;clé&gt;</c> de façon atomique avec l'empreinte du corps (SHA-256, ou HMAC-SHA256 si <see cref="IdempotencyOptions.FingerprintKey"/> est posée), puis conserve la réponse
/// (2xx et 4xx) pour la rejouer. Une réponse 5xx ou une exception libère la clé.
/// Erreurs : <c>400 idempotency.key_required</c>, <c>400 idempotency.key_invalid</c>, <c>409 idempotency.in_progress</c>, <c>422 idempotency.key_reused</c>.
/// </summary>
public sealed class IdempotencyFilter : IAsyncResourceFilter
{
    private static readonly string[] StoredHeaders = ["Content-Type", "Location"];

    private readonly IIdempotencyStore _store;
    private readonly IdempotencyOptions _options;
    private readonly ILogger<IdempotencyFilter> _logger;
    private readonly IEstablishmentContext _establishment;

    /// <summary>Crée le filtre.</summary>
    public IdempotencyFilter(IIdempotencyStore store, IOptions<IdempotencyOptions> options, ILogger<IdempotencyFilter> logger, IEstablishmentContext establishment)
    {
        _store = store;
        _options = options.Value;
        _logger = logger;
        _establishment = establishment;
    }

    /// <inheritdoc />
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        var cancellationToken = http.RequestAborted;

        if (!http.Request.Headers.TryGetValue(IdempotencyOptions.HeaderName, out var values) || values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
        {
            context.Result = Problem(Error.Validation("idempotency.key_required", "The Idempotency-Key header is required."), StatusCodes.Status400BadRequest);
            return;
        }

        if (values.Count > 1 || !Guid.TryParse(values[0], out var keyValue))
        {
            context.Result = Problem(Error.Validation("idempotency.key_invalid", "The Idempotency-Key header must be a UUID."), StatusCodes.Status400BadRequest);
            return;
        }

        // Clé : utilisateur, établissement actif (« none » sans contexte), méthode, chemin et chaîne de requête, puis la clé du client (REV-09-005).
        var establishment = _establishment.EstablishmentId?.ToString("D") ?? "none";
        var storeKey = $"idem:{Subject(http.User)}:{establishment}:{http.Request.Method}:{HashTarget(http.Request)}:{keyValue:D}";
        var fingerprint = await ComputeFingerprintAsync(http.Request, _options.FingerprintKey, cancellationToken);

        var reservation = await _store.TryReserveAsync(storeKey, fingerprint, _options.ReservationTtl, cancellationToken);
        switch (reservation.Outcome)
        {
            case IdempotencyOutcome.FingerprintMismatch:
                context.Result = Problem(
                    new Error("idempotency.key_reused", "The Idempotency-Key was already used with a different request body.", ErrorCategory.InvalidOperation),
                    StatusCodes.Status422UnprocessableEntity);
                return;
            case IdempotencyOutcome.InProgress:
                context.Result = Problem(Error.Conflict("idempotency.in_progress", "A request with this Idempotency-Key is still being processed."), StatusCodes.Status409Conflict);
                return;
            case IdempotencyOutcome.Completed:
                context.Result = new StoredResponseResult(reservation.Response!);
                return;
        }

        await ExecuteReservedAsync(context, next, storeKey, reservation.Token!);
    }

    private async Task ExecuteReservedAsync(ResourceExecutingContext context, ResourceExecutionDelegate next, string storeKey, string token)
    {
        var http = context.HttpContext;
        var originalBody = http.Response.Body;
        await using var buffer = new MemoryStream();
        http.Response.Body = buffer;

        ResourceExecutedContext executed;
        try
        {
            executed = await next();
        }
        catch
        {
            http.Response.Body = originalBody;
            await ReleaseAsync(storeKey, token);
            throw;
        }

        http.Response.Body = originalBody;
        var status = http.Response.StatusCode;

        if (executed.Exception is not null && !executed.ExceptionHandled || status >= StatusCodes.Status500InternalServerError)
        {
            await ReleaseAsync(storeKey, token);
        }
        else
        {
            var headers = new Dictionary<string, string>();
            foreach (var name in StoredHeaders)
            {
                if (http.Response.Headers.TryGetValue(name, out var header) && header.Count > 0)
                    headers[name] = header.ToString();
            }

            try
            {
                await _store.CompleteAsync(storeKey, token, new IdempotentResponse(status, headers, buffer.ToArray()), _options.ResponseRetention, CancellationToken.None);
            }
            catch (Exception exception)
            {
                // La réponse est déjà produite : un échec du magasin ne doit pas la perdre ; la réservation expirera seule.
                _logger.LogWarning(exception, "Could not store the idempotent response for key {Key}", storeKey);
            }
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody, CancellationToken.None);
    }

    private async Task ReleaseAsync(string storeKey, string token)
    {
        try
        {
            await _store.ReleaseAsync(storeKey, token, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not release the idempotency key {Key}", storeKey);
        }
    }

    private static string Subject(ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

    /// <summary>Empreinte SHA-256 (hexadécimal minuscule) du chemin et de la chaîne de requête : la clé de réservation n'expose ni jeton ni adresse.</summary>
    private static string HashTarget(HttpRequest request) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{request.Path.Value}{request.QueryString.Value}")));

    private static async Task<string> ComputeFingerprintAsync(HttpRequest request, byte[]? key, CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        request.Body.Position = 0;
        var hash = key is { Length: > 0 }
            ? await HMACSHA256.HashDataAsync(key, request.Body, cancellationToken)
            : await SHA256.HashDataAsync(request.Body, cancellationToken);
        request.Body.Position = 0;
        return Convert.ToHexString(hash);
    }

    private static ObjectResult Problem(Error error, int status)
    {
        var problem = ProblemDetailsWriter.Create(status, error.Code, error.Category, error.Message);
        var result = new ObjectResult(problem) { StatusCode = status };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    /// <summary>Rejoue une réponse conservée (statut, en-têtes utiles, corps) en ajoutant <c>Idempotency-Replayed: true</c>.</summary>
    private sealed class StoredResponseResult(IdempotentResponse response) : IActionResult
    {
        public async Task ExecuteResultAsync(ActionContext context)
        {
            var http = context.HttpContext;
            http.Response.StatusCode = response.StatusCode;
            foreach (var (name, value) in response.Headers)
                http.Response.Headers[name] = value;
            http.Response.Headers[IdempotencyOptions.ReplayedHeaderName] = "true";
            http.Response.ContentLength = response.Body.Length;
            await http.Response.Body.WriteAsync(response.Body, http.RequestAborted);
        }
    }
}
