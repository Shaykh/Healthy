using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Validators;

public class UpdateMedicalRecordCommandValidatorTests
{
    private readonly UpdateMedicalRecordCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyRecordId_WhenValidating_ThenHasError()
    {
        var command = new UpdateMedicalRecordCommand(Guid.Empty, "Title", "Content", DateTime.UtcNow.Date);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateMedicalRecordCommand.RecordId));
    }

    [Fact]
    public async Task GivenEmptyTitle_WhenValidating_ThenHasError()
    {
        var command = new UpdateMedicalRecordCommand(Guid.NewGuid(), "", "Content", DateTime.UtcNow.Date);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateMedicalRecordCommand.Title));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdateMedicalRecordCommand(Guid.NewGuid(), "Title", "Content", DateTime.UtcNow.Date);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
