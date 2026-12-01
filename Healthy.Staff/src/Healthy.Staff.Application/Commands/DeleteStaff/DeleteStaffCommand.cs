using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Commande de suppression (logique) d'un membre du personnel.
/// </summary>
public sealed record DeleteStaffCommand(Guid StaffId) : ICommand<Result>;
