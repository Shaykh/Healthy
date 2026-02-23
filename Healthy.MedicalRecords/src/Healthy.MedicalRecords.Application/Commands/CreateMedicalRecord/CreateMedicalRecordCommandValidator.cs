using FluentValidation;

namespace Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;

public sealed class CreateMedicalRecordCommandValidator : AbstractValidator<CreateMedicalRecordCommand>
{
    public CreateMedicalRecordCommandValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");

        RuleFor(x => x.RecordType)
            .NotEmpty()
            .WithMessage("Record type is required.")
            .MaximumLength(50)
            .WithMessage("Record type cannot exceed 50 characters.");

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
