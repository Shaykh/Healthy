using FluentValidation;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Commands.UpdateMyProfessionalProfile;

/// <summary>Validateur de <see cref="UpdateMyProfessionalProfileCommand"/> (forme ; les règles métier sont dans le domaine).</summary>
public sealed class UpdateMyProfessionalProfileCommandValidator : AbstractValidator<UpdateMyProfessionalProfileCommand>
{
    public UpdateMyProfessionalProfileCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Profession).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Gender).MaximumLength(30).Must(g => Genders.IsValid(Genders.Normalise(g))).WithMessage("The gender must be 'female' or 'male'.");
        RuleFor(x => x.OrderNumber).MaximumLength(100);
        RuleFor(x => x.Bio).MaximumLength(2000);
        RuleFor(x => x.SpecialtyCodes).NotNull().Must(c => c is null || c.Count <= 10).WithMessage("At most 10 specialties are allowed.");
        RuleForEach(x => x.SpecialtyCodes).NotEmpty().MaximumLength(100);
    }
}
