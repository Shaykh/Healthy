using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Validators;

public class DeleteMedicalRecordCommandValidatorTests
{
    private readonly DeleteMedicalRecordCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyRecordId_WhenValidating_ThenHasError()
    {
        var command = new DeleteMedicalRecordCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteMedicalRecordCommand.RecordId));
    }

    [Fact]
    public async Task GivenValidRecordId_WhenValidating_ThenNoErrors()
    {
        var command = new DeleteMedicalRecordCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
