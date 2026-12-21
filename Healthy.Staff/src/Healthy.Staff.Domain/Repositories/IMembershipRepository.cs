namespace Healthy.Staff.Domain.Repositories;

/// <summary>
/// Accès aux appartenances. Les méthodes sans mention contraire s'exécutent au titre du contexte d'établissement actif (RLS et filtre EF) : l'appelant positionne
/// ce contexte, lu à chaque ouverture de connexion. Les liens (<see cref="MembershipLink"/>) sont transverses.
/// </summary>
public interface IMembershipRepository
{
    /// <summary>Appartenance du contexte actif, ou <see langword="null"/> si elle n'est pas visible.</summary>
    Task<Membership?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Appartenance du contexte actif dont l'empreinte du jeton est celle donnée, ou <see langword="null"/>.</summary>
    Task<Membership?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Membres et invitations de l'établissement actif, du plus ancien au plus récent.</summary>
    Task<IReadOnlyList<Membership>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Appartenances de l'établissement actif (invitée ou active) portant l'adresse normalisée donnée.</summary>
    Task<IReadOnlyList<Membership>> FindOpenByEmailAsync(string normalisedEmail, CancellationToken cancellationToken = default);

    /// <summary>Appartenance (hors révoquée) d'un professionnel dans l'établissement actif, ou <see langword="null"/>.</summary>
    Task<Membership?> FindOpenByProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Nombre d'administrateurs actifs de l'établissement actif (RG-017).</summary>
    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute une appartenance.</summary>
    Task AddAsync(Membership membership, CancellationToken cancellationToken = default);

    /// <summary>Crée ou met à jour le lien transverse de l'appartenance (même transaction).</summary>
    Task SyncLinkAsync(Membership membership, CancellationToken cancellationToken = default);

    /// <summary>Liens d'appartenance d'un professionnel, tous établissements confondus (transverse).</summary>
    Task<IReadOnlyList<MembershipLink>> GetLinksAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Établissements ayant au moins une appartenance (lien transverse) : les établissements dont les actes sont à republier (<c>republish-directory</c>).</summary>
    Task<IReadOnlyList<Guid>> GetLinkedEstablishmentIdsAsync(CancellationToken cancellationToken = default);

    /// <summary>Liens du professionnel auxquels le rôle <c>practitioner</c> est promis (RG-016).</summary>
    Task<IReadOnlyList<MembershipLink>> GetPendingPractitionerLinksAsync(Guid professionalId, CancellationToken cancellationToken = default);
}
