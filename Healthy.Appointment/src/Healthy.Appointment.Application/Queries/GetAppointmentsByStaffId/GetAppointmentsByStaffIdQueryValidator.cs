using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Validateur de <c>GetAppointmentsByStaffIdQuery</c>.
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
