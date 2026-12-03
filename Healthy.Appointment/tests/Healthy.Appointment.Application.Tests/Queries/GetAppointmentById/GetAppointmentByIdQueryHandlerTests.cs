using Healthy.Appointment.Application.Queries.GetAppointmentById;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Queries.GetAppointmentById;

public class GetAppointmentByIdQueryHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly GetAppointmentByIdQueryHandler _handler;

    public GetAppointmentByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _handler = new GetAppointmentByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointmentId_WhenQuerying_ThenReturnsAppointmentDto()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var query = new GetAppointmentByIdQuery(appointmentId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(appointmentId);
        result.Value.PatientId.ShouldBe(appointment.PatientId.Value);
        result.Value.StaffId.ShouldBe(appointment.StaffId.Value);
    }

    [Fact]
    public async Task GivenNonExistentAppointmentId_WhenQuerying_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var query = new GetAppointmentByIdQuery(appointmentId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Appointment>(Error.NotFound("Appointment", appointmentId)));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
