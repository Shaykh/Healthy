using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>
/// Lien transverse (hors RLS) d'un professionnel vers l'une de ses appartenances : identifiants, rôles et statut seulement, <b>aucune adresse ni aucun nom</b>.
/// Exception à l'isolation par établissement, de même nature que la vue <c>practitioner_establishments</c> de Directory : elle seule permet de lire les appartenances
/// d'un professionnel dans tous ses établissements. Son identifiant est celui de l'appartenance ; elle est écrite dans la même transaction que celle-ci.
/// Lecteurs autorisés : la synchronisation Keycloak (Task 8), la recherche du support (US-016) et l'octroi du rôle <c>practitioner</c> à la vérification (RG-016).
/// </summary>
/// <remarks>
/// La propriété <see cref="LinkedEstablishmentId"/> ne s'appelle pas <c>EstablishmentId</c> à dessein : ce n'est pas une colonne d'isolation, la table n'est pas
/// <see cref="IEstablishmentScoped"/>.
/// </remarks>
public sealed class MembershipLink : Entity
{
    private MembershipLink()
    {
    }

    /// <summary>Identifiant du professionnel ; absent tant que l'invitation n'est pas acceptée.</summary>
    public Guid? ProfessionalId { get; private set; }

    /// <summary>Établissement de l'appartenance (identifiant seulement).</summary>
    public Guid LinkedEstablishmentId { get; private set; }

    /// <summary>Rôles détenus.</summary>
    public IReadOnlyList<string> Roles { get; private set; } = [];

    /// <summary>Statut enregistré de l'appartenance.</summary>
    public MembershipStatus Status { get; private set; }

    /// <summary>Expiration de l'invitation.</summary>
    public DateTime? ExpiresAt { get; private set; }

    /// <summary>Le rôle <c>practitioner</c> est promis au professionnel dès sa vérification (RG-016).</summary>
    public bool PendingPractitionerGrant { get; private set; }

    /// <summary>Statut à l'instant donné (expiration d'une invitation comprise).</summary>
    public MembershipStatus EffectiveStatus(DateTime now) =>
        Status == MembershipStatus.Invited && ExpiresAt is { } expiresAt && now > expiresAt ? MembershipStatus.Expired : Status;

    /// <summary>Crée le lien d'une appartenance.</summary>
    public static MembershipLink From(Membership membership)
    {
        var link = new MembershipLink { Id = membership.Id, LinkedEstablishmentId = membership.EstablishmentId };
        link.Apply(membership);
        return link;
    }

    /// <summary>Recopie l'état courant de l'appartenance.</summary>
    public void Apply(Membership membership)
    {
        ProfessionalId = membership.ProfessionalId;
        Roles = membership.Roles.ToList();
        Status = membership.Status;
        ExpiresAt = membership.ExpiresAt;
        PendingPractitionerGrant = membership.PendingPractitionerGrant;
        UpdatedAt = DateTime.UtcNow;
    }
}
