using Healthy.Notification.Domain.Entities;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>Accès aux projections d'e-mail : coordonnées des professionnels (transverse) et administrateurs d'établissement (sous RLS).</summary>
public interface IEmailProjectionRepository
{
    /// <summary>Lit les coordonnées d'un professionnel.</summary>
    Task<ProfessionalContact?> GetContactAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute les coordonnées d'un professionnel.</summary>
    Task AddContactAsync(ProfessionalContact contact, CancellationToken cancellationToken = default);

    /// <summary>Lit une appartenance projetée (établissement actif positionné par l'appelant).</summary>
    Task<EstablishmentAdmin?> GetAdminAsync(Guid membershipId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une appartenance projetée.</summary>
    Task AddAdminAsync(EstablishmentAdmin admin, CancellationToken cancellationToken = default);

    /// <summary>Liste les identifiants des professionnels administrateurs actifs de l'établissement actif.</summary>
    Task<IReadOnlyList<Guid>> GetActiveAdminProfessionalIdsAsync(Guid establishmentId, CancellationToken cancellationToken = default);
}
