namespace Healthy.Shared.Application.Establishments;

/// <summary>
/// Contexte d'établissement du traitement en cours (requête HTTP, événement consommé, tâche planifiée), en lecture.
/// Alimente le filtre global EF Core et les variables de session PostgreSQL (<c>app.establishment_id</c>, <c>app.patient_id</c>) de la RLS.
/// </summary>
public interface IEstablishmentContext
{
    /// <summary>Établissement actif, ou <see langword="null"/> quand aucun n'est actif (aucune ligne d'établissement n'est alors visible).</summary>
    Guid? EstablishmentId { get; }

    /// <summary>Patient actif (portée patient), ou <see langword="null"/>.</summary>
    Guid? PatientId { get; }
}
