using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Validateur de <c>GetAppointmentsByDateRangeQuery</c>.
/// </summary>
public sealed class GetAppointmentsByDateRangeQueryValidator : AbstractValidator<GetAppointmentsByDateRangeQuery>
{
    public GetAppointmentsByDateRangeQueryValidator()
    {
        RuleFor(x => x.StartDate)
            .NotEmpty()
            .WithMessage("Start date is required.");

        RuleFor(x => x.EndDate)
            .NotEmpty()
            .WithMessage("End date is required.")
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("End date must be greater than or equal to start date.");

        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID cannot be empty.")
            .When(x => x.PatientId.HasValue);

        RuleFor(x => x.StaffId)
            .NotEmpty()
            .WithMessage("Staff ID cannot be empty.")
            .When(x => x.StaffId.HasValue);
    }
}
