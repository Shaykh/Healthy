using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Commands.UpdateStaff;

/// <summary>
/// Commande de mise à jour d'un membre du personnel existant.
/// </summary>
public sealed record UpdateStaffCommand(
    Guid StaffId,
    string FirstName,
    string LastName,
    StaffType StaffType,
    string Role,
    string? Department = null,
    IReadOnlyList<string>? Specialties = null,
    IReadOnlyList<StaffScheduleEntryDto>? Schedule = null,
    string? Email = null,
    string? PhoneNumber = null) : ICommand<Result<StaffResponse>>;
