using Healthy.Appointment.Application.DTOs;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Mappings;

/// <summary>
/// Extension methods for mapping Appointment aggregates to DTOs.
/// </summary>
public static class AppointmentMappingExtensions
{
    /// <summary>
    /// Maps an Appointment aggregate to an AppointmentResponse.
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
    /// Maps a collection of Appointment aggregates to AppointmentResponse collection.
    /// </summary>
    public static IEnumerable<AppointmentResponse> ToResponse(this IEnumerable<AppointmentAggregate> appointments)
    {
        return appointments.Select(ToResponse);
    }
}
