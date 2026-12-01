using FluentValidation;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Validateur de <c>GetStaffByIdQuery</c>.
/// </summary>
public sealed class GetStaffByIdQueryValidator : AbstractValidator<GetStaffByIdQuery>
{
    public GetStaffByIdQueryValidator()
    {
        RuleFor(x => x.StaffId)
            .NotEmpty()
            .WithMessage("Staff ID is required.");
    }
}
