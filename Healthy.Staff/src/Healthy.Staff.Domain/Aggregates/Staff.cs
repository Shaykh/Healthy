using Healthy.Staff.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain.Aggregates;

/// <summary>
/// Aggregate root representing a staff member. Staff can be medical (doctors, nurses, etc.) or non-medical (receptionists, admin, etc.).
/// </summary>
public sealed class Staff : AggregateRoot
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string EmployeeNumber { get; private set; } = string.Empty;
    public StaffType StaffType { get; private set; }
    public string Role { get; private set; } = string.Empty;
    /// <summary>Department/Service the staff member is assigned to (e.g. Emergency, Surgery). Required for medical staff.</summary>
    public string? Department { get; private set; }
    /// <summary>Specialties (e.g. Cardiology, Pediatrics). Medical staff can have many.</summary>
    public IReadOnlyList<string> Specialties => SpecialtiesData.AsReadOnly();
    /// <summary>Backing list for persistence; use Specialties for read-only access.</summary>
    public List<string> SpecialtiesData { get; private set; } = [];
    /// <summary>Recurring weekly schedule slots (e.g. Monday 09:00–17:00). Service staffing is managed according to this schedule.</summary>
    public IReadOnlyList<StaffScheduleEntry> Schedule => ScheduleData.AsReadOnly();
    /// <summary>Backing list for persistence; use Schedule for read-only access.</summary>
    public List<StaffScheduleEntry> ScheduleData { get; private set; } = [];
    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }

    private Staff()
    {
    }

    private Staff(
        Guid id,
        string firstName,
        string lastName,
        string employeeNumber,
        StaffType staffType,
        string role,
        string? department = null,
        IEnumerable<string>? specialties = null,
        IEnumerable<StaffScheduleEntry>? schedule = null,
        string? email = null,
        string? phoneNumber = null)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        EmployeeNumber = employeeNumber;
        StaffType = staffType;
        Role = role;
        Department = department?.Trim();
        SpecialtiesData.AddRange((specialties ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
        if (schedule != null)
            ScheduleData.AddRange(schedule);
        Email = email;
        PhoneNumber = phoneNumber;
    }

    /// <summary>
    /// Creates a new staff member (medical or non-medical). Medical staff must have a department (service). Staff can have multiple specialties.
    /// Staff services are managed according to their schedule (recurring weekly slots).
    /// </summary>
    public static Result<Staff> Create(
        string firstName,
        string lastName,
        string employeeNumber,
        StaffType staffType,
        string role,
        string? department = null,
        IEnumerable<string>? specialties = null,
        IEnumerable<StaffScheduleEntry>? schedule = null,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure<Staff>(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure<Staff>(Error.Validation("Last name is required."));

        if (string.IsNullOrWhiteSpace(employeeNumber))
            return Result.Failure<Staff>(Error.Validation("Employee number is required."));

        if (string.IsNullOrWhiteSpace(role))
            return Result.Failure<Staff>(Error.Validation("Role is required."));

        if (staffType == StaffType.Medical && string.IsNullOrWhiteSpace(department))
            return Result.Failure<Staff>(Error.Validation("Department is required for medical staff."));

        if (schedule != null)
        {
            foreach (var entry in schedule)
            {
                var validated = StaffScheduleEntry.Create(entry.DayOfWeek, entry.StartTime, entry.EndTime);
                if (validated.IsFailure)
                    return Result.Failure<Staff>(validated.Error);
            }
        }

        var staff = new Staff(
            Guid.NewGuid(),
            firstName.Trim(),
            lastName.Trim(),
            employeeNumber.Trim(),
            staffType,
            role.Trim(),
            department?.Trim(),
            specialties,
            schedule,
            email?.Trim(),
            phoneNumber?.Trim());

        staff.RaiseDomainEvent(new StaffCreatedEvent(
            staff.Id,
            staff.FirstName,
            staff.LastName,
            staff.EmployeeNumber,
            staff.StaffType,
            staff.Role,
            staff.Department,
            staff.Specialties.ToList(),
            staff.Schedule.ToList(),
            staff.Email,
            staff.PhoneNumber));

        return Result.Success(staff);
    }

    /// <summary>
    /// Updates staff member information. Medical staff must have a department (service). Schedule can be updated (recurring weekly slots).
    /// </summary>
    public Result Update(
        string firstName,
        string lastName,
        StaffType staffType,
        string role,
        string? department = null,
        IEnumerable<string>? specialties = null,
        IEnumerable<StaffScheduleEntry>? schedule = null,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure(Error.Validation("Last name is required."));

        if (string.IsNullOrWhiteSpace(role))
            return Result.Failure(Error.Validation("Role is required."));

        if (staffType == StaffType.Medical && string.IsNullOrWhiteSpace(department))
            return Result.Failure(Error.Validation("Department is required for medical staff."));

        if (schedule != null)
        {
            foreach (var entry in schedule)
            {
                var validated = StaffScheduleEntry.Create(entry.DayOfWeek, entry.StartTime, entry.EndTime);
                if (validated.IsFailure)
                    return Result.Failure(validated.Error);
            }
        }

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        StaffType = staffType;
        Role = role.Trim();
        Department = department?.Trim();
        SpecialtiesData.Clear();
        SpecialtiesData.AddRange((specialties ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
        ScheduleData.Clear();
        if (schedule != null)
            ScheduleData.AddRange(schedule);
        Email = email?.Trim();
        PhoneNumber = phoneNumber?.Trim();

        RaiseDomainEvent(new StaffUpdatedEvent(
            Id,
            FirstName,
            LastName,
            EmployeeNumber,
            StaffType,
            Role,
            Department,
            Specialties.ToList(),
            Schedule.ToList(),
            Email,
            PhoneNumber));

        return Result.Success();
    }

    /// <summary>
    /// Gets the staff member's full name.
    /// </summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}
