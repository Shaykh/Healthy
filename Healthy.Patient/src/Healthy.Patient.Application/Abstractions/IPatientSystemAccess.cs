namespace Healthy.Patient.Application.Abstractions;

/// <summary>
/// Motif nommé d'un accès système à la table <c>Patients</c> (RLS forcée, itération 13, correction du point d'arrêt 2). Chaque motif correspond à un chemin légitime qui n'a pas de
/// contexte patient ; la liste est fermée et vérifiée par un test d'architecture (seuls les types nommés commencent une portée).
/// </summary>
public enum PatientSystemReason
{
    /// <summary>Routes héritées <c>/api/patients</c> (personnel : réception, soignants) : gestion de la file des patients par l'équipe.</summary>
    LegacyStaffRoutes,

    /// <summary>Consommateurs <c>patient.identity-sync.*</c> : traitement d'un événement sans requête, donc sans jeton de patient.</summary>
    IdentitySynchronisation,

    /// <summary>Support : changement du numéro d'un compte après vérification d'identité (<c>supportChangePatientPhone</c>, POL-193).</summary>
    SupportPhoneChange,

    /// <summary>Tâche de suppression des comptes échus : liste des patients dus (le traitement de chaque patient se place ensuite sous son contexte).</summary>
    AccountDeletionTask,

    /// <summary>Commande d'exploitation <c>republish-profiles</c> (itération 16) : liste des identifiants des patients non supprimés pour le rattrapage des projections (la lecture de chaque patient se place ensuite sous son contexte).</summary>
    ProjectionRepublish
}

/// <summary>
/// Portée d'accès système à <c>Patients</c> : tant qu'une portée est ouverte dans le flux d'exécution, la connexion de base de données porte
/// <c>app.patient_system = 'on'</c> et la politique <c>patient_system_access</c> laisse passer la ligne. <b>Jamais active par défaut</b> : elle n'est ouverte que par les types nommés
/// de <see cref="PatientSystemReason"/>, pour la durée stricte du traitement (<c>using</c>), et libérée ensuite.
/// </summary>
public interface IPatientSystemAccess
{
    /// <summary>Indique si une portée système est ouverte dans le flux d'exécution courant.</summary>
    bool IsActive { get; }

    /// <summary>Ouvre une portée système pour le motif donné jusqu'à la libération de l'objet retourné (les portées s'imbriquent ; la précédente est restaurée).</summary>
    IDisposable Begin(PatientSystemReason reason);
}
