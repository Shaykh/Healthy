using FluentValidation;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Commands.CreateStaff;

/// <summary>
/// Validateur de <c>CreateStaffCommand</c>.
/// </summary>
public sealed class CreateStaffCommandValidator : AbstractValidator<CreateStaffCommand>
{
    public CreateStaffCommandValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty()
            .WithMessage("First name is required.")
            .MaximumLength(100)
            .WithMessage("First name cannot exceed 100 characters.");

        RuleFor(x => x.LastName)
            .NotEmpty()
            .WithMessage("Last name is required.")
            .MaximumLength(100)
            .WithMessage("Last name cannot exceed 100 characters.");

        RuleFor(x => x.StaffType)
            .IsInEnum()
            .WithMessage("Staff type must be Medical or NonMedical.");

        RuleFor(x => x.Department)
            .NotEmpty()
            .WithMessage("Department is required for medical staff.")
            .When(x => x.StaffType == StaffType.Medical);

        RuleFor(x => x.Department)
            .MaximumLength(100)
            .WithMessage("Department cannot exceed 100 characters.")
            .When(x => x.Department != null);

        RuleFor(x => x.Role)
            .NotEmpty()
            .WithMessage("Role is required.")
            .MaximumLength(100)
            .WithMessage("Role cannot exceed 100 characters.");

        RuleFor(x => x.Department)
            .MaximumLength(100)
            .WithMessage("Department cannot exceed 100 characters.")
            .When(x => x.Department != null);

        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Email must be a valid email address.")
            .MaximumLength(255)
            .WithMessage("Email cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.Email));

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(50)
            .WithMessage("Phone number cannot exceed 50 characters.")
            .When(x => x.PhoneNumber != null);

        RuleForEach(x => x.Schedule)
            .ChildRules(s =>
            {
                s.RuleFor(x => x.DayOfWeek)
                    .InclusiveBetween(0, 6)
                    .WithMessage("DayOfWeek must be between 0 (Sunday) and 6 (Saturday).");
                s.RuleFor(x => x.EndTime)
                    .GreaterThan(x => x.StartTime)
                    .WithMessage("EndTime must be after StartTime.");
            })
            .When(x => x.Schedule != null && x.Schedule.Count > 0);
    }
}
