using FluentValidation;

namespace Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;

public sealed class UpdateMedicalRecordCommandValidator : AbstractValidator<UpdateMedicalRecordCommand>
{
    public UpdateMedicalRecordCommandValidator()
    {
        RuleFor(x => x.RecordId)
            .NotEmpty()
            .WithMessage("Record ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Title is required.")
            .MaximumLength(500)
            .WithMessage("Title cannot exceed 500 characters.");

        RuleFor(x => x.Content)
            .MaximumLength(10000)
            .WithMessage("Content cannot exceed 10000 characters.");
    }
}
