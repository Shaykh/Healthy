using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.LeaveWaitlist;

/// <summary>Quitte la liste d'attente (<c>leaveWaitlist</c>, D12).</summary>
public sealed record LeaveWaitlistCommand(Guid EntryId) : ICommand<Result>;
