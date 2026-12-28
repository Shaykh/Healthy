using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.BookAppointment;

/// <summary>
/// Réserve un créneau (<c>bookAppointment</c>, US-050). <paramref name="PatientId"/> vise une personne à charge (D7) ; <paramref name="Type"/> vaut <c>first</c> par défaut ;
/// <paramref name="WaitlistOfferId"/> réserve le créneau d'une offre de liste d'attente (D12).
/// </summary>
public sealed record BookAppointmentCommand(
    Guid ProfessionalId, Guid SiteId, Guid ActId, DateTime Start, Guid SlotId, Guid? PatientId, string? Type, string PaymentMode, Guid? WaitlistOfferId)
    : ICommand<Result<AppointmentResponse>>;
