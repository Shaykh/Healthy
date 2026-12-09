using FluentValidation;

namespace Healthy.Staff.Application.Queries.ListPendingProfessionalVerifications;

/// <summary>Validateur de <see cref="ListPendingProfessionalVerificationsQuery"/>.</summary>
public sealed class ListPendingProfessionalVerificationsQueryValidator : AbstractValidator<ListPendingProfessionalVerificationsQuery>
{
    public ListPendingProfessionalVerificationsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
