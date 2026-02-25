using Healthy.Staff.Application.DTOs;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Mappings;

/// <summary>
/// Extension methods for mapping Staff aggregates to DTOs.
/// </summary>
public static class StaffMappingExtensions
{
    /// <summary>
    /// Maps a Staff aggregate to a StaffResponse.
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
    /// Maps a collection of Staff aggregates to StaffResponse collection.
    /// </summary>
    public static IEnumerable<StaffResponse> ToResponse(this IEnumerable<StaffAggregate> staffList)
    {
        return staffList.Select(ToResponse);
    }
}
