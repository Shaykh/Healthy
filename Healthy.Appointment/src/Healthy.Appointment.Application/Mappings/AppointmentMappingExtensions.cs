using Healthy.Appointment.Application.DTOs;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Mappings;

/// <summary>
/// Méthodes d'extension de conversion des agrégats <c>Appointment</c> en DTO.
/// </summary>
public static class AppointmentMappingExtensions
{
    /// <summary>
    /// Convertit un agrégat <c>Appointment</c> en <c>AppointmentResponse</c>.
    /// </summary>
    public static AppointmentResponse ToResponse(this AppointmentAggregate appointment)
    {
        return new AppointmentResponse
        {
            Id = appointment.Id,
            Code = appointment.Code,
            PatientId = appointment.PatientId.Value,
            StaffId = appointment.StaffId.Value,
            StartTime = appointment.AppointmentTime.StartTime,
            EndTime = appointment.AppointmentTime.EndTime,
            Status = appointment.Status.Value,
            Notes = appointment.Notes,
            CancellationReason = appointment.CancellationReason
        };
    }

    /// <summary>
    /// Convertit une collection d'agrégats <c>Appointment</c> en collection de <c>AppointmentResponse</c>.
    /// </summary>
    public static IEnumerable<AppointmentResponse> ToResponse(this IEnumerable<AppointmentAggregate> appointments)
    {
        return appointments.Select(ToResponse);
    }
}
