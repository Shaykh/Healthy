using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Identity;

/// <summary>
/// Contrôle ABAC des ressources (conditions <c>x-abac</c> de <c>openapi.yaml</c>, sécurité § 3), appelé par le handler après le chargement de la ressource
/// (guide A.4 et A.7). Chaque méthode renvoie un <see cref="Result"/> : un échec est une erreur <see cref="ErrorCategory.NotFound"/>
/// (<see cref="AccessGuardErrors.OutOfScope"/>) que le handler propage telle quelle, pour répondre <c>404</c> à une ressource hors portée (sécurité § 1, point 4).
/// La condition <c>care-relationship</c> arrive avec Appointment (itérations 15 et 16) ; <c>own-agenda</c> est livrée avec les actes (itération 12, D13).
/// </summary>
public interface IAccessGuard
{
    /// <summary>Condition <c>self</c> (patient) : <paramref name="patientId"/> est l'identifiant patient de l'utilisateur (claim <c>patient_id</c>).</summary>
    /// <param name="patientId">Identifiant patient de la ressource.</param>
    Result IsSelf(Guid patientId);

    /// <summary>Condition <c>self</c> (professionnel) : <paramref name="professionalId"/> est l'identifiant professionnel de l'utilisateur (claim <c>professional_id</c>).</summary>
    /// <param name="professionalId">Identifiant professionnel de la ressource.</param>
    Result IsSelfProfessional(Guid professionalId);

    /// <summary>
    /// Condition <c>self-or-guardian</c> : <see cref="IsSelf"/>, ou l'utilisateur est responsable du patient (délégation lue par <see cref="IGuardianshipReader"/>).
    /// Asynchrone car la délégation peut venir d'un autre service.
    /// </summary>
    /// <param name="patientId">Identifiant patient de la ressource.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<Result> IsSelfOrGuardianAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Condition <c>active-establishment</c> : <paramref name="establishmentId"/> est l'établissement actif de la requête.</summary>
    /// <param name="establishmentId">Établissement de la ressource.</param>
    Result IsActiveEstablishment(Guid establishmentId);

    /// <summary>
    /// Condition <c>own-agenda</c> (POL-141, D13) : l'utilisateur est <c>establishment_admin</c> de l'établissement actif (tous les agendas), ou <c>practitioner</c>
    /// de l'établissement actif et <paramref name="professionalId"/> est son propre identifiant professionnel (claim <c>professional_id</c>).
    /// </summary>
    /// <param name="professionalId">Professionnel propriétaire de l'agenda ou de l'acte.</param>
    Result IsOwnAgenda(Guid professionalId);
}
