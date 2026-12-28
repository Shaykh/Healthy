using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>Annule un rendez-vous (<c>cancelAppointment</c>). <paramref name="Reason"/> est un texte libre de 500 caractères au plus (V11) : conservé avec le rendez-vous, jamais publié ni journalisé.</summary>
public sealed record CancelAppointmentCommand(Guid AppointmentId, string? Reason) : ICommand<Result<AppointmentResponse>>;
