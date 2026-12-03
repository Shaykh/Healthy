using Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Queries.GetAppointmentsByStaffId;

public class GetAppointmentsByStaffIdQueryHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly GetAppointmentsByStaffIdQueryHandler _handler;

    public GetAppointmentsByStaffIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _handler = new GetAppointmentsByStaffIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidStaffId_WhenQuerying_ThenReturnsAppointmentDtos()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var appointment1 = TestDataBuilder.CreateAppointment(staffId: TestDataBuilder.CreateStaffId(staffId));
        var appointment2 = TestDataBuilder.CreateAppointment(staffId: TestDataBuilder.CreateStaffId(staffId));
        var appointments = new[] { appointment1, appointment2 };
        var query = new GetAppointmentsByStaffIdQuery(staffId);

        _repositoryMock
            .Setup(r => r.GetByStaffIdAsync(It.IsAny<StaffId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(appointments));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GivenInvalidStaffId_WhenQuerying_ThenReturnsFailure()
    {
        // Arrange
        var query = new GetAppointmentsByStaffIdQuery(Guid.Empty);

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
        var staffId = Guid.NewGuid();
        var query = new GetAppointmentsByStaffIdQuery(staffId);

        _repositoryMock
            .Setup(r => r.GetByStaffIdAsync(It.IsAny<StaffId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<Domain.Aggregates.Appointment>>(Array.Empty<Domain.Aggregates.Appointment>()));

        // Act
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.ShouldBeEmpty();
    }
}
