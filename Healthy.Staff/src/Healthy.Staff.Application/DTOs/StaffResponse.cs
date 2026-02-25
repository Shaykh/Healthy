using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// Response for staff member information.
/// </summary>
public sealed record StaffResponse
{
    public Guid Id { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public StaffType StaffType { get; init; }
    public string Role { get; init; } = string.Empty;
    /// <summary>Department (service) the staff is assigned to (e.g. Emergency, Surgery). Required for medical staff.</summary>
    public string? Department { get; init; }
    /// <summary>Specialties (medical staff can have many).</summary>
    public IReadOnlyList<string> Specialties { get; init; } = [];
    /// <summary>Recurring weekly schedule slots; staff services are managed according to this schedule.</summary>
    public IReadOnlyList<StaffScheduleEntryDto> Schedule { get; init; } = [];
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
