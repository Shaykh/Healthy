using FluentValidation;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Validator for GetStaffByIdQuery.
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
