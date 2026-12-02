using FluentValidation;

namespace Healthy.Patient.Application.Queries.GetPatientById;

/// <summary>
/// Validateur de <c>GetPatientByIdQuery</c>.
/// </summary>
public sealed class GetPatientByIdQueryValidator : AbstractValidator<GetPatientByIdQuery>
{
    public GetPatientByIdQueryValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");
    }
}
