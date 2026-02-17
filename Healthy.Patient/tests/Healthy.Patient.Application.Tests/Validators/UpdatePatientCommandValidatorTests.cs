using Healthy.Patient.Application.Commands.UpdatePatient;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class UpdatePatientCommandValidatorTests
{
    private readonly UpdatePatientCommandValidator _validator;

    public UpdatePatientCommandValidatorTests()
    {
        _validator = new UpdatePatientCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdatePatientCommand(
            Guid.NewGuid(),
            "Jane",
            "Doe",
            new DateOnly(1990, 5, 15),
            "jane@example.com",
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var command = new UpdatePatientCommand(
            Guid.Empty,
            "Jane",
            "Doe",
            new DateOnly(1990, 5, 15));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdatePatientCommand.PatientId));
    }

    [Fact]
    public async Task GivenEmptyFirstName_WhenValidating_ThenHasError()
    {
        var command = new UpdatePatientCommand(
            Guid.NewGuid(),
            "",
            "Doe",
            new DateOnly(1990, 5, 15));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdatePatientCommand.FirstName));
    }

    [Fact]
    public async Task GivenDateOfBirthInFuture_WhenValidating_ThenHasError()
    {
        var command = new UpdatePatientCommand(
            Guid.NewGuid(),
            "Jane",
            "Doe",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdatePatientCommand.DateOfBirth));
    }
}
