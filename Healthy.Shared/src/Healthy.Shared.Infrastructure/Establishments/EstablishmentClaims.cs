using System.Security.Claims;
using System.Text.Json;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>
/// Constantes et lecture du claim <c>establishments</c> (sécurité § 2.2) et de l'en-tête de l'établissement actif, partagées par les services et la Gateway.
/// Format du claim : JSON <c>[{"id":"&lt;uuid&gt;","roles":["…"]}]</c>.
/// </summary>
public static class EstablishmentClaims
{
    /// <summary>En-tête HTTP de l'établissement actif, validé par la Gateway puis revérifié par les services.</summary>
    public const string HeaderName = "X-Establishment-Id";

    /// <summary>Type du claim listant les établissements du porteur du jeton.</summary>
    public const string ClaimType = "establishments";

    /// <summary>Type du claim portant l'identifiant patient d'un patient authentifié.</summary>
    public const string PatientClaimType = "patient_id";

    /// <summary>Sérialise une liste d'établissements au format du claim (rôles vides ; les rôles d'établissement arrivent à l'itération 11).</summary>
    public static string Serialize(IEnumerable<Guid> establishmentIds) =>
        JsonSerializer.Serialize(establishmentIds.Select(id => new { id, roles = Array.Empty<string>() }));

    /// <summary>
    /// Indique si <paramref name="establishmentId"/> figure dans les claims <c>establishments</c> de l'utilisateur. Tolère les deux formes que produit
    /// l'authentification JWT : un claim portant le tableau JSON, ou un claim par objet. Une valeur illisible n'accorde aucune appartenance.
    /// </summary>
    public static bool IsMember(ClaimsPrincipal user, Guid establishmentId)
    {
        foreach (var claim in user.FindAll(ClaimType))
        {
            if (ContainsEstablishment(claim.Value, establishmentId))
                return true;
        }

        return false;
    }

    /// <summary>Lit le claim <c>patient_id</c> ; <see langword="null"/> s'il est absent ou n'est pas un UUID.</summary>
    public static Guid? GetPatientId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst(PatientClaimType)?.Value, out var id) ? id : null;

    private static bool ContainsEstablishment(string json, Guid establishmentId)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Array => document.RootElement.EnumerateArray().Any(element => IsEstablishment(element, establishmentId)),
                JsonValueKind.Object => IsEstablishment(document.RootElement, establishmentId),
                _ => false
            };
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsEstablishment(JsonElement element, Guid establishmentId) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty("id", out var id)
        && id.ValueKind == JsonValueKind.String
        && Guid.TryParse(id.GetString(), out var parsed)
        && parsed == establishmentId;
}
