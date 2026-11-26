using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Query to get a staff member by ID.
/// </summary>
public sealed record GetStaffByIdQuery(Guid StaffId) : IQuery<Result<StaffResponse>>;
