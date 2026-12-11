using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Commands.SuspendProfessional;

/// <summary>Suspend un professionnel (<c>suspendProfessional</c>, POL-192, RG-015) ; <c>CancelUpcomingAppointments</c> est transmis dans l'événement.</summary>
public sealed record SuspendProfessionalCommand(Guid ProfessionalId, string? Reason, DateTime? Until, bool CancelUpcomingAppointments) : ICommand<Result<ProfessionalResponse>>;
