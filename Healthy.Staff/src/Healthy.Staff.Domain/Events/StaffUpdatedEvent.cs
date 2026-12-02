using Healthy.Shared.Domain.Events;
using StaffType = Healthy.Staff.Domain.StaffType;

namespace Healthy.Staff.Domain.Events;

/// <summary>
/// Événement de domaine levé à la mise à jour d'un membre du personnel.
/// </summary>
public sealed record StaffUpdatedEvent(
    Guid StaffId,
    string FirstName,
    string LastName,
    string EmployeeNumber,
    StaffType StaffType,
    string Role,
    string? Department,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<StaffScheduleEntry> Schedule,
    string? Email,
    string? PhoneNumber) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
