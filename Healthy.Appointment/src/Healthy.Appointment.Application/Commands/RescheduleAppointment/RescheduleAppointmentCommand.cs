using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>Déplace un rendez-vous vers un nouveau créneau (<c>rescheduleAppointment</c>) ; même praticien, même acte, site du même établissement (V3).</summary>
public sealed record RescheduleAppointmentCommand(Guid AppointmentId, Guid ProfessionalId, Guid SiteId, Guid ActId, DateTime Start, Guid SlotId) : ICommand<Result<AppointmentResponse>>;
