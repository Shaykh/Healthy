using Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Queries.GetAppointmentsByPatientId;

public class GetAppointmentsByPatientIdQueryHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly GetAppointmentsByPatientIdQueryHandler _handler;

    public GetAppointmentsByPatientIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _handler = new GetAppointmentsByPatientIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidPatientId_WhenQuerying_ThenReturnsAppointmentDtos()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var appointment1 = TestDataBuilder.CreateAppointment(patientId: TestDataBuilder.CreatePatientId(patientId));
        var appointment2 = TestDataBuilder.CreateAppointment(patientId: TestDataBuilder.CreatePatientId(patientId));
        var appointments = new[] { appointment1, appointment2 };
        var query = new GetAppointmentsByPatientIdQuery(patientId);

        _repositoryMock
            .Setup(r => r.GetByPatientIdAsync(It.IsAny<PatientId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(appointments));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GivenInvalidPatientId_WhenQuerying_ThenReturnsFailure()
    {
        // Arrange
        var query = new GetAppointmentsByPatientIdQuery(Guid.Empty);

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenNoAppointments_WhenQuerying_ThenReturnsEmptyList()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var query = new GetAppointmentsByPatientIdQuery(patientId);

        _repositoryMock
            .Setup(r => r.GetByPatientIdAsync(It.IsAny<PatientId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(Array.Empty<Domain.Aggregates.Appointment>()));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.ShouldBeEmpty();
    }
}
