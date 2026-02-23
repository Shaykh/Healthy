using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Validators;

public class CreateMedicalRecordCommandValidatorTests
{
    private readonly CreateMedicalRecordCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var command = new CreateMedicalRecordCommand(Guid.Empty, "Diagnosis", "Title", "Content", DateTime.UtcNow.Date);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateMedicalRecordCommand.PatientId));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new CreateMedicalRecordCommand(Guid.NewGuid(), "Diagnosis", "Title", "Content", DateTime.UtcNow.Date);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
