using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Application.Tests.Helpers;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Mappings;

public class AppointmentMappingExtensionsTests
{
    [Fact]
    public void GivenAppointment_WhenMappingToDto_ThenDtoIsCreatedCorrectly()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(
            id: appointmentId,
            patientId: TestDataBuilder.CreatePatientId(patientId),
            staffId: TestDataBuilder.CreateStaffId(staffId),
            notes: "Test notes");

        // Act
        var dto = appointment.ToResponse();

        // Assert
        dto.ShouldNotBeNull();
        dto.Id.ShouldBe(appointmentId);
        dto.PatientId.ShouldBe(patientId);
        dto.StaffId.ShouldBe(staffId);
        dto.StartTime.ShouldBe(appointment.AppointmentTime.StartTime);
        dto.EndTime.ShouldBe(appointment.AppointmentTime.EndTime);
        dto.Status.ShouldBe(appointment.Status.Value);
        dto.Notes.ShouldBe("Test notes");
    }

    [Fact]
    public void GivenAppointmentWithCancellationReason_WhenMappingToDto_ThenCancellationReasonIsIncluded()
    {
        // Arrange
        var appointment = TestDataBuilder.CreateAppointment();
        appointment.Cancel("Cancellation reason");

        // Act
        var dto = appointment.ToResponse();

        // Assert
        dto.CancellationReason.ShouldBe("Cancellation reason");
    }

    [Fact]
    public void GivenAppointmentCollection_WhenMappingToDtos_ThenAllDtosAreCreated()
    {
        // Arrange
        var appointment1 = TestDataBuilder.CreateAppointment();
        var appointment2 = TestDataBuilder.CreateAppointment();
        var appointments = new[] { appointment1, appointment2 };

        // Act
        var dtos = appointments.ToResponse();

        // Assert
        dtos.ShouldNotBeNull();
        dtos.Count().ShouldBe(2);
        dtos.First().Id.ShouldBe(appointment1.Id);
        dtos.Last().Id.ShouldBe(appointment2.Id);
    }
}
