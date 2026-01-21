using Healthy.Appointment.Application.Queries.GetAppointmentById;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class GetAppointmentByIdQueryValidatorTests
{
    private readonly GetAppointmentByIdQueryValidator _validator;

    public GetAppointmentByIdQueryValidatorTests()
    {
        _validator = new GetAppointmentByIdQueryValidator();
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var query = new GetAppointmentByIdQuery(Guid.NewGuid());

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var query = new GetAppointmentByIdQuery(Guid.Empty);

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetAppointmentByIdQuery.AppointmentId));
    }
}
