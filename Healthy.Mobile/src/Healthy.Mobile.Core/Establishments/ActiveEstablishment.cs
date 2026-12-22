using System.Text.Json;
using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Core.Establishments;

/// <summary>Appartenance du professionnel à un établissement (claim <c>establishments</c> : <c>[{"id":"&lt;uuid&gt;","roles":["…"]}]</c>).</summary>
/// <param name="Id">Identifiant de l'établissement.</param>
/// <param name="Roles">Rôles détenus dans cet établissement.</param>
public sealed record EstablishmentMembership(Guid Id, IReadOnlyList<string> Roles);

/// <summary>Noms des rôles d'établissement tels qu'ils figurent dans le claim <c>establishments</c> (sécurité § 2).</summary>
public static class EstablishmentRoles
{
    /// <summary>Praticien.</summary>
    public const string Practitioner = "practitioner";

    /// <summary>Remplaçant.</summary>
    public const string Replacement = "replacement";

    /// <summary>Secrétariat.</summary>
    public const string Secretary = "secretary";

    /// <summary>Accueil.</summary>
    public const string Reception = "reception";

    /// <summary>Administration de l'établissement.</summary>
    public const string EstablishmentAdmin = "establishment_admin";
}

/// <summary>Mémoire de l'établissement actif choisi (préférences de l'appareil, implémentée par l'application) ; un identifiant, aucune donnée personnelle.</summary>
public interface IActiveEstablishmentStore
{
    /// <summary>Identifiant mémorisé, ou <see langword="null"/>.</summary>
    Guid? Load();

    /// <summary>Mémorise le choix.</summary>
    void Save(Guid establishmentId);

    /// <summary>Oublie le choix (déconnexion).</summary>
    void Clear();
}

/// <summary>Établissement actif de Seneya Pro (D12) : choisi parmi le claim <c>establishments</c>, transmis par <c>X-Establishment-Id</c>.</summary>
public interface IActiveEstablishment
{
    /// <summary>Appartenances du jeton d'accès courant ; vide sans session.</summary>
    IReadOnlyList<EstablishmentMembership> Memberships { get; }

    /// <summary>Identifiant de l'établissement actif ; <see langword="null"/> tant qu'aucun n'est choisi (plusieurs appartenances) ou sans appartenance.</summary>
    Guid? CurrentId { get; }

    /// <summary>Appartenance de l'établissement actif.</summary>
    EstablishmentMembership? Current { get; }

    /// <summary>Claim <c>professional_id</c> du jeton, ou <see langword="null"/>.</summary>
    Guid? ProfessionalId { get; }

    /// <summary>Vrai si le rôle dans l'établissement actif permet de choisir le praticien (secrétariat, accueil, administration) ; le praticien et le remplaçant n'ont que leur agenda.</summary>
    bool CanChoosePractitioner { get; }

    /// <summary>Choisit l'établissement actif et le mémorise ; faux si le professionnel n'en est pas membre.</summary>
    bool Select(Guid establishmentId);

    /// <summary>Oublie le choix mémorisé.</summary>
    void Clear();
}

/// <summary>
/// Implémentation sur le jeton d'accès courant : le claim est relu à chaque accès (le jeton se renouvelle), un choix mémorisé qui n'est plus dans le claim
/// est ignoré, un seul établissement est actif d'office.
/// </summary>
public sealed class ActiveEstablishmentService : IActiveEstablishment
{
    private readonly IAccessTokenSource _tokens;
    private readonly IActiveEstablishmentStore _store;

    /// <summary>Crée le service.</summary>
    public ActiveEstablishmentService(IAccessTokenSource tokens, IActiveEstablishmentStore store)
    {
        _tokens = tokens;
        _store = store;
    }

    /// <inheritdoc />
    public IReadOnlyList<EstablishmentMembership> Memberships => Parse(JwtClaims.Claim(_tokens.AccessToken, "establishments"));

    /// <inheritdoc />
    public Guid? CurrentId => Current?.Id;

    /// <inheritdoc />
    public EstablishmentMembership? Current
    {
        get
        {
            var memberships = Memberships;
            if (_store.Load() is { } stored && memberships.FirstOrDefault(m => m.Id == stored) is { } remembered)
            {
                return remembered;
            }

            return memberships.Count == 1 ? memberships[0] : null;
        }
    }

    /// <inheritdoc />
    public Guid? ProfessionalId =>
        JwtClaims.Claim(_tokens.AccessToken, "professional_id") is { ValueKind: JsonValueKind.String } value && Guid.TryParse(value.GetString(), out var id) ? id : null;

    /// <inheritdoc />
    public bool CanChoosePractitioner =>
        Current?.Roles.Any(role => role is EstablishmentRoles.Secretary or EstablishmentRoles.Reception or EstablishmentRoles.EstablishmentAdmin) ?? false;

    /// <inheritdoc />
    public bool Select(Guid establishmentId)
    {
        if (Memberships.All(m => m.Id != establishmentId))
        {
            return false;
        }

        _store.Save(establishmentId);
        return true;
    }

    /// <inheritdoc />
    public void Clear() => _store.Clear();

    /// <summary>Lit le claim, quelle que soit sa forme (tableau, objet unique, ou JSON dans une chaîne) ; une valeur illisible ne donne aucune appartenance.</summary>
    private static IReadOnlyList<EstablishmentMembership> Parse(JsonElement? claim)
    {
        if (claim is not { } element)
        {
            return [];
        }

        try
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                using var inner = JsonDocument.Parse(element.GetString() ?? string.Empty);
                return Parse(inner.RootElement.Clone());
            }

            return element.ValueKind switch
            {
                JsonValueKind.Array => element.EnumerateArray().Select(Read).OfType<EstablishmentMembership>().ToList(),
                JsonValueKind.Object => Read(element) is { } single ? [single] : [],
                _ => [],
            };
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static EstablishmentMembership? Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("id", out var id)
            || id.ValueKind != JsonValueKind.String
            || !Guid.TryParse(id.GetString(), out var parsed))
        {
            return null;
        }

        var roles = element.TryGetProperty("roles", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => r.GetString()!).ToList()
            : [];
        return new EstablishmentMembership(parsed, roles);
    }
}

/// <summary>Pose l'en-tête <c>X-Establishment-Id</c> de l'établissement actif sur chaque appel (D12) ; aucun en-tête sans établissement actif, un en-tête déjà posé est conservé.</summary>
public sealed class ActiveEstablishmentHandler : DelegatingHandler
{
    /// <summary>Nom de l'en-tête validé par la Gateway.</summary>
    public const string HeaderName = "X-Establishment-Id";

    private readonly IActiveEstablishment _establishment;

    /// <summary>Crée le gestionnaire.</summary>
    public ActiveEstablishmentHandler(IActiveEstablishment establishment)
    {
        _establishment = establishment;
    }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Headers.Contains(HeaderName) && _establishment.CurrentId is { } id)
        {
            request.Headers.TryAddWithoutValidation(HeaderName, id.ToString());
        }

        return base.SendAsync(request, cancellationToken);
    }
}
