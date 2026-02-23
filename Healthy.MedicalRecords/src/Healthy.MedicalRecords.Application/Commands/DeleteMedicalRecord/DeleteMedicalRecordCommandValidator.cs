using FluentValidation;

namespace Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;

public sealed class DeleteMedicalRecordCommandValidator : AbstractValidator<DeleteMedicalRecordCommand>
{
    public DeleteMedicalRecordCommandValidator()
    {
        RuleFor(x => x.RecordId)
            .NotEmpty()
            .WithMessage("Record ID is required.");
    }
}
