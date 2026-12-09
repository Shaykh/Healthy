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

    /// <summary>Type du claim portant l'identifiant professionnel d'un professionnel authentifié.</summary>
    public const string ProfessionalClaimType = "professional_id";

    /// <summary>Sérialise une liste d'établissements au format du claim, sans rôle.</summary>
    public static string Serialize(IEnumerable<Guid> establishmentIds) =>
        Serialize(establishmentIds.Select(id => new EstablishmentMembership(id, [])));

    /// <summary>Sérialise des appartenances (identifiant et rôles) au format JSON du claim.</summary>
    public static string Serialize(IEnumerable<EstablishmentMembership> memberships) =>
        JsonSerializer.Serialize(memberships.Select(m => new { id = m.Id, roles = m.Roles }));

    /// <summary>Lit des appartenances au format JSON du claim (<c>[{"id":"&lt;uuid&gt;","roles":["…"]}]</c>).</summary>
    /// <param name="json">Tableau JSON.</param>
    /// <exception cref="JsonException">La valeur n'est pas un tableau JSON d'objets à <c>id</c> UUID.</exception>
    public static IReadOnlyList<EstablishmentMembership> ParseMemberships(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new JsonException("The establishments value must be a JSON array.");

        return document.RootElement.EnumerateArray()
            .Select(element => ReadMembership(element) ?? throw new JsonException("Each establishment must be an object with a UUID 'id'."))
            .ToList();
    }

    /// <summary>
    /// Appartenances (établissement et rôles) de l'utilisateur d'après ses claims <c>establishments</c>, quelle que soit la forme du claim (tableau JSON ou
    /// un claim par objet) ; une valeur illisible est ignorée. Sert à lister « mes établissements » (itération 12).
    /// </summary>
    public static IReadOnlyList<EstablishmentMembership> GetMemberships(ClaimsPrincipal user) =>
        user.FindAll(ClaimType).SelectMany(claim => ReadMemberships(claim.Value)).ToList();

    /// <summary>
    /// Rôles que l'utilisateur détient dans <paramref name="establishmentId"/> d'après le claim <c>establishments</c> ; vide hors appartenance ou si le claim est illisible.
    /// </summary>
    public static IReadOnlySet<string> GetRoles(ClaimsPrincipal user, Guid establishmentId)
    {
        var roles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in user.FindAll(ClaimType))
        {
            foreach (var membership in ReadMemberships(claim.Value).Where(m => m.Id == establishmentId))
                roles.UnionWith(membership.Roles);
        }

        return roles;
    }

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

    /// <summary>Lit le claim <c>professional_id</c> ; <see langword="null"/> s'il est absent ou n'est pas un UUID.</summary>
    public static Guid? GetProfessionalId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst(ProfessionalClaimType)?.Value, out var id) ? id : null;

    private static bool ContainsEstablishment(string json, Guid establishmentId) =>
        ReadMemberships(json).Any(m => m.Id == establishmentId);

    // Tolère un claim portant le tableau JSON ou un claim par objet ; une valeur illisible ne donne aucune appartenance.
    private static List<EstablishmentMembership> ReadMemberships(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Array => document.RootElement.EnumerateArray().Select(ReadMembership).OfType<EstablishmentMembership>().ToList(),
                JsonValueKind.Object => ReadMembership(document.RootElement) is { } single ? [single] : [],
                _ => []
            };
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static EstablishmentMembership? ReadMembership(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("id", out var id)
            || id.ValueKind != JsonValueKind.String
            || !Guid.TryParse(id.GetString(), out var parsed))
            return null;

        var roles = element.TryGetProperty("roles", out var rolesElement) && rolesElement.ValueKind == JsonValueKind.Array
            ? rolesElement.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => r.GetString()!).ToList()
            : [];
        return new EstablishmentMembership(parsed, roles);
    }
}
