using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Query to get a staff member by ID.
/// </summary>
public sealed record GetStaffByIdQuery(Guid StaffId) : IQuery<Result<StaffResponse>>;
