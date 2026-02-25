using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Commands.CreateStaff;

/// <summary>
/// Command to create a new staff member.
/// </summary>
public sealed record CreateStaffCommand(
    string FirstName,
    string LastName,
    StaffType StaffType,
    string Role,
    string? Department = null,
    IReadOnlyList<string>? Specialties = null,
    IReadOnlyList<StaffScheduleEntryDto>? Schedule = null,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<StaffResponse>>;
