namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Marqueur d'une entité rattachée à un patient. Un patient authentifié lit ses lignes dans tous les établissements :
/// le filtre global EF Core et la politique RLS acceptent la ligne quand le patient actif (<c>app.patient_id</c>) égale <see cref="PatientId"/>.
/// </summary>
public interface IPatientScoped
{
    /// <summary>Identifiant du patient concerné par la ligne.</summary>
    Guid PatientId { get; }
}
