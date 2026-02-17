using Healthy.Patient.Application.Commands.CreatePatient;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class CreatePatientCommandValidatorTests
{
    private readonly CreatePatientCommandValidator _validator;

    public CreatePatientCommandValidatorTests()
    {
        _validator = new CreatePatientCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new CreatePatientCommand(
            "Jane",
            "Doe",
            new DateOnly(1990, 5, 15),
            "jane@example.com",
            "+1234567890");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyFirstName_WhenValidating_ThenHasError()
    {
        var command = new CreatePatientCommand("", "Doe", new DateOnly(1990, 5, 15));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreatePatientCommand.FirstName));
    }

    [Fact]
    public async Task GivenEmptyLastName_WhenValidating_ThenHasError()
    {
        var command = new CreatePatientCommand("Jane", "", new DateOnly(1990, 5, 15));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreatePatientCommand.LastName));
    }

    [Fact]
    public async Task GivenDateOfBirthInFuture_WhenValidating_ThenHasError()
    {
        var command = new CreatePatientCommand(
            "Jane",
            "Doe",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreatePatientCommand.DateOfBirth));
    }

    [Fact]
    public async Task GivenFirstNameExceedingMaxLength_WhenValidating_ThenHasError()
    {
        var command = new CreatePatientCommand(
            new string('a', 101),
            "Doe",
            new DateOnly(1990, 5, 15));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreatePatientCommand.FirstName));
    }

    [Fact]
    public async Task GivenInvalidEmail_WhenValidating_ThenHasError()
    {
        var command = new CreatePatientCommand(
            "Jane",
            "Doe",
            new DateOnly(1990, 5, 15),
            "not-an-email");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreatePatientCommand.Email));
    }

    [Fact]
    public async Task GivenNullEmail_WhenValidating_ThenValid()
    {
        var command = new CreatePatientCommand("Jane", "Doe", new DateOnly(1990, 5, 15), null, null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
