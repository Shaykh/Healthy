using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.SuspendEstablishment;

/// <summary>Suspension d'un établissement par un administrateur de la plateforme (<c>suspendEstablishment</c>, RG-015, POL-192).</summary>
public sealed record SuspendEstablishmentCommand(Guid EstablishmentId, string? Reason, DateTime? Until, bool CancelUpcomingAppointments) : ICommand<Result<EstablishmentResponse>>;
