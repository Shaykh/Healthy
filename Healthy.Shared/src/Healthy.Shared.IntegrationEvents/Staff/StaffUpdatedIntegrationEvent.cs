namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Événement d'intégration publié lorsqu'un membre du personnel est mis à jour.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record StaffUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du membre du personnel.</summary>
    public Guid StaffId { get; init; }
    /// <summary>Prénom.</summary>
    public string FirstName { get; init; } = string.Empty;
    /// <summary>Nom de famille.</summary>
    public string LastName { get; init; } = string.Empty;
    /// <summary>Matricule de l'employé.</summary>
    public string EmployeeNumber { get; init; } = string.Empty;
    /// <summary>Type de personnel : <c>Medical</c> ou <c>NonMedical</c>.</summary>
    public string StaffType { get; init; } = string.Empty;
    /// <summary>Rôle du membre du personnel.</summary>
    public string Role { get; init; } = string.Empty;
    /// <summary>Service (département) auquel le membre du personnel est affecté (par exemple Emergency, Surgery).</summary>
    public string? Department { get; init; }
    /// <summary>Spécialités du membre du personnel.</summary>
    public IReadOnlyList<string> Specialties { get; init; } = [];
    /// <summary>Emploi du temps hebdomadaire récurrent.</summary>
    public IReadOnlyList<StaffScheduleEntryDto> Schedule { get; init; } = [];
    /// <summary>Adresse e-mail, facultative.</summary>
    public string? Email { get; init; }
    /// <summary>Numéro de téléphone, facultatif.</summary>
    public string? PhoneNumber { get; init; }
}
