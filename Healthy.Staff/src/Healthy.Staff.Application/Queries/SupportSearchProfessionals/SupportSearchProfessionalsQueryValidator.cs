using FluentValidation;

namespace Healthy.Staff.Application.Queries.SupportSearchProfessionals;

/// <summary>Validateur de <see cref="SupportSearchProfessionalsQuery"/>.</summary>
public sealed class SupportSearchProfessionalsQueryValidator : AbstractValidator<SupportSearchProfessionalsQuery>
{
    public SupportSearchProfessionalsQueryValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320);
    }
}
