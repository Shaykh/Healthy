using Healthy.Compliance.Domain.Entities;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Repositories;

/// <summary>Accès aux consentements ; les lectures sont bornées par la RLS (<c>app.patient_id</c>) en plus du contrôle <c>IAccessGuard</c> du handler.</summary>
public interface IConsentRepository
{
    /// <summary>Obtient un consentement par son identifiant (<c>NotFound</c> s'il n'existe pas ou n'est pas visible).</summary>
    Task<Result<Consent>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Liste tout l'historique d'un patient, du plus récent au plus ancien.</summary>
    Task<IReadOnlyList<Consent>> ListByPatientAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Obtient le consentement actif (non retiré) d'une nature, ou <see langword="null"/>.</summary>
    Task<Consent?> GetActiveAsync(Guid patientId, string kind, CancellationToken cancellationToken = default);

    /// <summary>Patients qui ont un consentement actif de cette nature, tous patients confondus (rattrapage <c>republish-consents</c>) : identifiants seulement, par une fonction SQL bornée.</summary>
    Task<IReadOnlyList<Guid>> ListPatientIdsWithActiveConsentAsync(string kind, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un consentement ; la validation de la transaction est faite par l'unité de travail.</summary>
    Task AddAsync(Consent consent, CancellationToken cancellationToken = default);
}
