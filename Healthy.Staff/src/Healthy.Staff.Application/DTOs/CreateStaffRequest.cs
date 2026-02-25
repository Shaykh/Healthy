using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// Request for creating a new staff member.
/// </summary>
public sealed record CreateStaffRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public StaffType StaffType { get; init; }
    public string Role { get; init; } = string.Empty;
    /// <summary>Department (service) the staff is assigned to (e.g. Emergency, Surgery). Required for medical staff.</summary>
    public string? Department { get; init; }
    /// <summary>Specialties (medical staff can have many).</summary>
    public IReadOnlyList<string> Specialties { get; init; } = [];
    /// <summary>Recurring weekly schedule (e.g. Monday 09:00–17:00).</summary>
    public IReadOnlyList<StaffScheduleEntryDto> Schedule { get; init; } = [];
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
