using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.UpdateAct;

/// <summary>Modifie un acte de l'établissement actif (<c>updateAct</c>, POL-141, RG-018) ; condition <c>own-agenda</c> (D13).</summary>
public sealed record UpdateActCommand(Guid ActId, Guid ProfessionalId, string Label, int DurationMinutes, int FeeXof, int DepositXof, bool CmuCovered, bool OnlineBooking) : ICommand<Result<ActResponse>>;
