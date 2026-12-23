using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.UnblockSlots;

/// <summary>Levée d'un blocage (<c>unblockSlots</c>) : les créneaux libres du blocage sont rétablis.</summary>
public sealed record UnblockSlotsCommand(Guid BlockId) : ICommand;
