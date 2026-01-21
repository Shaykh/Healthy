using Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class GetAppointmentsByPatientIdQueryValidatorTests
{
    private readonly GetAppointmentsByPatientIdQueryValidator _validator;

    public GetAppointmentsByPatientIdQueryValidatorTests()
    {
        _validator = new GetAppointmentsByPatientIdQueryValidator();
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var query = new GetAppointmentsByPatientIdQuery(Guid.NewGuid());

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        // Arrange
        var query = new GetAppointmentsByPatientIdQuery(Guid.Empty);

        // Act
        var result = await _validator.ValidateAsync(query);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetAppointmentsByPatientIdQuery.PatientId));
    }
}
