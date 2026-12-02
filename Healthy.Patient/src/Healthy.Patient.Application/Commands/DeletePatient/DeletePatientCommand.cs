using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Commande de suppression (logique) d'un patient.
/// </summary>
public sealed record DeletePatientCommand(Guid PatientId) : ICommand<Result>;
