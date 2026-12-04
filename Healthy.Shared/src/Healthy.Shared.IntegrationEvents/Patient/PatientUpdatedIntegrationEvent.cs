namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Événement d'intégration publié lorsqu'un patient est mis à jour.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Prénom.</summary>
    public string FirstName { get; init; } = string.Empty;
    /// <summary>Nom de famille.</summary>
    public string LastName { get; init; } = string.Empty;
    /// <summary>Date de naissance du patient.</summary>
    public DateOnly DateOfBirth { get; init; }
    /// <summary>Adresse e-mail, facultative.</summary>
    public string? Email { get; init; }
    /// <summary>Numéro de téléphone, facultatif.</summary>
    public string? PhoneNumber { get; init; }
}
