namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Integration event published when a staff member is created.
/// </summary>
public sealed record StaffCreatedIntegrationEvent : IntegrationEvent
{
    public Guid StaffId { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string EmployeeNumber { get; init; } = string.Empty;
    /// <summary>Medical or NonMedical.</summary>
    public string StaffType { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    /// <summary>Department (service) the staff is assigned to (e.g. Emergency, Surgery).</summary>
    public string? Department { get; init; }
    public IReadOnlyList<string> Specialties { get; init; } = [];
    public IReadOnlyList<StaffScheduleEntryDto> Schedule { get; init; } = [];
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
