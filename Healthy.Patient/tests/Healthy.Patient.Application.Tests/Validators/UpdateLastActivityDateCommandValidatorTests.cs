using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class UpdateLastActivityDateCommandValidatorTests
{
    private readonly UpdateLastActivityDateCommandValidator _validator;

    public UpdateLastActivityDateCommandValidatorTests()
    {
        _validator = new UpdateLastActivityDateCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdateLastActivityDateCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var command = new UpdateLastActivityDateCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateLastActivityDateCommand.PatientId));
    }
}
