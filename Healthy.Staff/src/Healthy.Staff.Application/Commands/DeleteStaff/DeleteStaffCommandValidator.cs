using FluentValidation;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Validator for DeleteStaffCommand.
/// </summary>
public sealed class DeleteStaffCommandValidator : AbstractValidator<DeleteStaffCommand>
{
    public DeleteStaffCommandValidator()
    {
        RuleFor(x => x.StaffId)
            .NotEmpty()
            .WithMessage("Staff ID is required.");
    }
}
