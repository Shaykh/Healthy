using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.UpdateLastActivityDate;

/// <summary>
/// Commande de mise à jour de la date de dernière activité d'un patient.
/// </summary>
public sealed record UpdateLastActivityDateCommand(Guid PatientId) : ICommand<Result<PatientResponse>>;
