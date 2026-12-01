using FluentValidation;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Validateur de <c>DeleteStaffCommand</c>.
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
