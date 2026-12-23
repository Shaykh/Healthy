using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.BlockSlots;

/// <summary>Blocage d'une période d'un praticien (<c>blockSlots</c>, US-040) ; motif facultatif, jamais affiché au patient.</summary>
public sealed record BlockSlotsCommand(Guid ProfessionalId, DateTime From, DateTime To, string? Reason) : ICommand<Result<BlockResponse>>;
