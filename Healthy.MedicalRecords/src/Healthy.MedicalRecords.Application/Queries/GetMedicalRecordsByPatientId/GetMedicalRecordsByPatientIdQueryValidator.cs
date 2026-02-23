using FluentValidation;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;

public sealed class GetMedicalRecordsByPatientIdQueryValidator : AbstractValidator<GetMedicalRecordsByPatientIdQuery>
{
    public GetMedicalRecordsByPatientIdQueryValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");
    }
}
