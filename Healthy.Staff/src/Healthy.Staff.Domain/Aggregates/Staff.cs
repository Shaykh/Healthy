using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Events;

namespace Healthy.Staff.Domain.Aggregates;

/// <summary>
/// Racine d'agrégat représentant un membre du personnel, médical (médecins, infirmiers, etc.) ou non médical (réceptionnistes, administratifs, etc.).
/// </summary>
public sealed class Staff : AggregateRoot
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string EmployeeNumber { get; private set; } = string.Empty;
    public StaffType StaffType { get; private set; }
    public string Role { get; private set; } = string.Empty;
    /// <summary>Service d'affectation du membre du personnel (par exemple Emergency, Surgery). Obligatoire pour le personnel médical.</summary>
    public string? Department { get; private set; }
    /// <summary>Spécialités (par exemple Cardiology, Pediatrics). Le personnel médical peut en avoir plusieurs.</summary>
    public IReadOnlyList<string> Specialties => SpecialtiesData.AsReadOnly();
    /// <summary>Liste de support de la persistance ; utiliser <c>Specialties</c> pour un accès en lecture seule.</summary>
    public List<string> SpecialtiesData { get; private set; } = [];
    /// <summary>Créneaux hebdomadaires récurrents du planning (par exemple lundi de 09:00 à 17:00). Les effectifs des services sont gérés selon ce planning.</summary>
    public IReadOnlyList<StaffScheduleEntry> Schedule => ScheduleData.AsReadOnly();
    /// <summary>Liste de support de la persistance ; utiliser <c>Schedule</c> pour un accès en lecture seule.</summary>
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
    /// Crée un membre du personnel (médical ou non médical). Le personnel médical doit avoir un service d'affectation. Un membre peut avoir plusieurs spécialités.
    /// Les effectifs des services sont gérés selon le planning du membre (créneaux hebdomadaires récurrents).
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
    /// Met à jour les informations d'un membre du personnel. Le personnel médical doit avoir un service d'affectation. Le planning peut être mis à jour (créneaux hebdomadaires récurrents).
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
    /// Obtient le nom complet du membre du personnel.
    /// </summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}
