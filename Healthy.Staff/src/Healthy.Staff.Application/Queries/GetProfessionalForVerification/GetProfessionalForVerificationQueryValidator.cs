using FluentValidation;

namespace Healthy.Staff.Application.Queries.GetProfessionalForVerification;

/// <summary>Validateur de <see cref="GetProfessionalForVerificationQuery"/>.</summary>
public sealed class GetProfessionalForVerificationQueryValidator : AbstractValidator<GetProfessionalForVerificationQuery>
{
    public GetProfessionalForVerificationQueryValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
    }
}
