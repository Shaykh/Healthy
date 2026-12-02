using Healthy.Appointment.Domain.ValueObjects;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Helpers;

/// <summary>
/// Classe utilitaire de construction de données de test.
/// </summary>
public static class TestDataBuilder
{
    public static AppointmentAggregate CreateAppointment(
        Guid? id = null,
        PatientId? patientId = null,
        StaffId? staffId = null,
        AppointmentTime? appointmentTime = null,
        AppointmentStatus? status = null,
        string? code = null,
        string? notes = null)
    {
        id ??= Guid.NewGuid();
        patientId ??= PatientId.CreateNew();
        staffId ??= StaffId.CreateNew();

        if (appointmentTime == null)
        {
            var startTime = DateTime.UtcNow.AddDays(1);
            var endTime = startTime.AddHours(1);
            var timeResult = AppointmentTime.Create(startTime, endTime);
            appointmentTime = timeResult.Value;
        }

        status ??= AppointmentStatus.Scheduled;
        var dateReference = appointmentTime?.StartTime ?? DateTime.UtcNow.AddDays(1);
        code ??= AppointmentAggregate.GenerateCode("TEST", 1, dateReference);

        // Use reflection to access private constructor
        // Constructor signature: (Guid id, PatientId patientId, StaffId staffId, AppointmentTime appointmentTime, string code, string? notes = null)
        var constructor = typeof(AppointmentAggregate).GetConstructors(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .First(c => c.GetParameters().Length == 6);

        var appointment = (AppointmentAggregate)constructor.Invoke(
        [
            id.Value,
            patientId,
            staffId,
            appointmentTime,
            code,
            notes!
        ]);

        // Set status if needed (using reflection or a method if available)
        // For now, we'll create with default status and let tests handle state changes

        return appointment;
    }

    public static PatientId CreatePatientId(Guid? id = null) =>
        id.HasValue ? PatientId.Create(id.Value).Value : PatientId.CreateNew();

    public static StaffId CreateStaffId(Guid? id = null) =>
        id.HasValue ? StaffId.Create(id.Value).Value : StaffId.CreateNew();

    public static AppointmentTime CreateAppointmentTime(DateTime? startTime = null, DateTime? endTime = null)
    {
        startTime ??= DateTime.UtcNow.AddDays(1);
        endTime ??= startTime.Value.AddHours(1);
        return AppointmentTime.Create(startTime.Value, endTime.Value).Value;
    }
}
