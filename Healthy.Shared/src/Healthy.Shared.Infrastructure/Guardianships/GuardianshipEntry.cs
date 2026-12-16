namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>
/// Ligne de la projection <c>guardianships</c> (D5, itération 13) : le lien de responsabilité d'un patient (<see cref="GuardianPatientId"/>) envers une personne à
/// charge (<see cref="DependentPatientId"/>), tenu par chaque service consommateur à partir des événements <c>patient.dependent-*</c> (DAT P2 : aucune lecture de la
/// base de Patient). Un retrait est une <b>pierre tombale</b> (<see cref="RemovedAt"/>) : la ligne est conservée pour qu'un ajout plus ancien, livré après le retrait,
/// n'écrase pas le retrait. Ne porte que des identifiants et la nature du lien, aucune donnée de santé.
/// </summary>
public sealed class GuardianshipEntry
{
    /// <summary>Valeur de <see cref="GuardianKind"/> pour un représentant légal.</summary>
    public const string LegalRepresentative = "legal_representative";

    /// <summary>Valeur de <see cref="GuardianKind"/> pour un aidant.</summary>
    public const string Caregiver = "caregiver";

    /// <summary>Personne à charge.</summary>
    public Guid DependentPatientId { get; set; }

    /// <summary>Responsable.</summary>
    public Guid GuardianPatientId { get; set; }

    /// <summary>Nature du lien : <see cref="LegalRepresentative"/> ou <see cref="Caregiver"/> (vide tant qu'aucun événement n'a renseigné la nature).</summary>
    public string GuardianKind { get; set; } = string.Empty;

    /// <summary>Nature de la relation (parent, conjoint…), si connue.</summary>
    public string? Relationship { get; set; }

    /// <summary>Date (UTC) du retrait, ou <see langword="null"/> si le lien est actif.</summary>
    public DateTime? RemovedAt { get; set; }

    /// <summary>Date (UTC, <c>OccurredOn</c> de l'événement) du dernier événement appliqué : un événement plus ancien est ignoré (insensibilité à l'ordre).</summary>
    public DateTime LastEventAt { get; set; }
}
