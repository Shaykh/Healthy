using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Command to delete a staff member (soft delete).
/// </summary>
public sealed record DeleteStaffCommand(Guid StaffId) : ICommand<Result>;
