namespace Healthy.Shared.IntegrationEvents.MedicalRecords;

/// <summary>
/// Événement d'intégration publié lorsqu'un dossier médical est mis à jour.
/// </summary>
[EventClassification(DataClassification.Health)]
public sealed record MedicalRecordUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du dossier médical.</summary>
    public Guid RecordId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Type du dossier médical (par exemple <c>Registration</c>).</summary>
    public string RecordType { get; init; } = string.Empty;
    /// <summary>Titre du dossier médical.</summary>
    public string Title { get; init; } = string.Empty;
    /// <summary>Date du dossier médical.</summary>
    public DateTime RecordDate { get; init; }
}
