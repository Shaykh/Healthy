using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Requête d'obtention d'un membre du personnel par son identifiant.
/// </summary>
public sealed record GetStaffByIdQuery(Guid StaffId) : IQuery<Result<StaffResponse>>;
