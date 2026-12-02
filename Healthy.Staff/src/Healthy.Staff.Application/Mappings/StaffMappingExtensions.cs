using Healthy.Staff.Application.DTOs;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Mappings;

/// <summary>
/// Méthodes d'extension de conversion des agrégats <c>Staff</c> en DTO.
/// </summary>
public static class StaffMappingExtensions
{
    /// <summary>
    /// Convertit un agrégat <c>Staff</c> en <c>StaffResponse</c>.
    /// </summary>
    public static StaffResponse ToResponse(this StaffAggregate staff)
    {
        return new StaffResponse
        {
            Id = staff.Id,
            EmployeeNumber = staff.EmployeeNumber,
            FirstName = staff.FirstName,
            LastName = staff.LastName,
            FullName = staff.FullName,
            StaffType = staff.StaffType,
            Role = staff.Role,
            Department = staff.Department,
            Specialties = staff.Specialties.ToList(),
            Schedule = staff.Schedule.Select(s => new StaffScheduleEntryDto { DayOfWeek = s.DayOfWeek, StartTime = s.StartTime, EndTime = s.EndTime }).ToList(),
            Email = staff.Email,
            PhoneNumber = staff.PhoneNumber
        };
    }

    /// <summary>
    /// Convertit une collection d'agrégats <c>Staff</c> en collection de <c>StaffResponse</c>.
    /// </summary>
    public static IEnumerable<StaffResponse> ToResponse(this IEnumerable<StaffAggregate> staffList)
    {
        return staffList.Select(ToResponse);
    }
}
