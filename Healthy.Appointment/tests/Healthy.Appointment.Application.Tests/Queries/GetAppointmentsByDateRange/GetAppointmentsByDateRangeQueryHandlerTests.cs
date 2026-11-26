using Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Queries.GetAppointmentsByDateRange;

public class GetAppointmentsByDateRangeQueryHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly GetAppointmentsByDateRangeQueryHandler _handler;

    public GetAppointmentsByDateRangeQueryHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _handler = new GetAppointmentsByDateRangeQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidDateRange_WhenQuerying_ThenReturnsAppointmentDtos()
    {
        // Arrange
        var startDate = DateTime.UtcNow.Date;
        var endDate = startDate.AddDays(7);
        var appointment1 = TestDataBuilder.CreateAppointment();
        var appointment2 = TestDataBuilder.CreateAppointment();
        var appointments = new[] { appointment1, appointment2 };
        var query = new GetAppointmentsByDateRangeQuery(startDate, endDate);

        _repositoryMock
            .Setup(r => r.GetByDateRangeAsync(startDate, endDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(appointments));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GivenDateRangeWithPatientFilter_WhenQuerying_ThenReturnsFilteredAppointments()
    {
        // Arrange
        var startDate = DateTime.UtcNow.Date;
        var endDate = startDate.AddDays(7);
        var patientId = Guid.NewGuid();
        var appointment1 = TestDataBuilder.CreateAppointment(patientId: TestDataBuilder.CreatePatientId(patientId));
        var appointment2 = TestDataBuilder.CreateAppointment(); // Different patient
        var appointments = new[] { appointment1, appointment2 };
        var query = new GetAppointmentsByDateRangeQuery(startDate, endDate, patientId);

        _repositoryMock
            .Setup(r => r.GetByDateRangeAsync(startDate, endDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(appointments));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(1);
        result.Value.First().PatientId.ShouldBe(patientId);
    }

    [Fact]
    public async Task GivenDateRangeWithStaffFilter_WhenQuerying_ThenReturnsFilteredAppointments()
    {
        // Arrange
        var startDate = DateTime.UtcNow.Date;
        var endDate = startDate.AddDays(7);
        var staffId = Guid.NewGuid();
        var appointment1 = TestDataBuilder.CreateAppointment(staffId: TestDataBuilder.CreateStaffId(staffId));
        var appointment2 = TestDataBuilder.CreateAppointment(); // Different staff
        var appointments = new[] { appointment1, appointment2 };
        var query = new GetAppointmentsByDateRangeQuery(startDate, endDate, null, staffId);

        _repositoryMock
            .Setup(r => r.GetByDateRangeAsync(startDate, endDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(appointments));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(1);
        result.Value.First().StaffId.ShouldBe(staffId);
    }

    [Fact]
    public async Task GivenNoAppointments_WhenQuerying_ThenReturnsEmptyList()
    {
        // Arrange
        var startDate = DateTime.UtcNow.Date;
        var endDate = startDate.AddDays(7);
        var query = new GetAppointmentsByDateRangeQuery(startDate, endDate);

        _repositoryMock
            .Setup(r => r.GetByDateRangeAsync(startDate, endDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(Array.Empty<Domain.Aggregates.Appointment>()));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.ShouldBeEmpty();
    }
}
