using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.CreateAct;

/// <summary>Crée un acte dans l'établissement actif (<c>createAct</c>, POL-141, RG-018) ; condition <c>own-agenda</c> (D13).</summary>
public sealed record CreateActCommand(Guid ProfessionalId, string Label, int DurationMinutes, int FeeXof, int DepositXof, bool CmuCovered, bool OnlineBooking) : ICommand<Result<ActResponse>>;
