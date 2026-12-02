using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Commands.CreateStaff;

/// <summary>
/// Commande de création d'un membre du personnel.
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
