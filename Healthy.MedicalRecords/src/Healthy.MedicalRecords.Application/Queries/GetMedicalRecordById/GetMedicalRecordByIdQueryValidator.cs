using FluentValidation;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;

public sealed class GetMedicalRecordByIdQueryValidator : AbstractValidator<GetMedicalRecordByIdQuery>
{
    public GetMedicalRecordByIdQueryValidator()
    {
        RuleFor(x => x.RecordId)
            .NotEmpty()
            .WithMessage("Record ID is required.");
    }
}
