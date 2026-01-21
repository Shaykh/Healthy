using Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class GetAppointmentsByStaffIdQueryValidatorTests
{
    private readonly GetAppointmentsByStaffIdQueryValidator _validator;

    public GetAppointmentsByStaffIdQueryValidatorTests()
    {
        _validator = new GetAppointmentsByStaffIdQueryValidator();
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var query = new GetAppointmentsByStaffIdQuery(Guid.NewGuid());

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyStaffId_WhenValidating_ThenHasError()
    {
        // Arrange
        var query = new GetAppointmentsByStaffIdQuery(Guid.Empty);

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetAppointmentsByStaffIdQuery.StaffId));
    }
}
