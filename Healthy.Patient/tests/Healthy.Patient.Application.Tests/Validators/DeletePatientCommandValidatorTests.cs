using Healthy.Patient.Application.Commands.DeletePatient;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class DeletePatientCommandValidatorTests
{
    private readonly DeletePatientCommandValidator _validator;

    public DeletePatientCommandValidatorTests()
    {
        _validator = new DeletePatientCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new DeletePatientCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var command = new DeletePatientCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeletePatientCommand.PatientId));
    }
}
