using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Validator for GetAppointmentsByStaffIdQuery.
/// </summary>
public sealed class GetAppointmentsByStaffIdQueryValidator : AbstractValidator<GetAppointmentsByStaffIdQuery>
{
    public GetAppointmentsByStaffIdQueryValidator()
    {
        RuleFor(x => x.StaffId)
            .NotEmpty()
            .WithMessage("Staff ID is required.");
    }
}
