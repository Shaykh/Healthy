using FluentValidation;
using Healthy.Appointment.Domain.Booking;

namespace Healthy.Appointment.Application.Commands.BookAppointment;

/// <summary>Valide la forme d'une réservation.</summary>
public sealed class BookAppointmentCommandValidator : AbstractValidator<BookAppointmentCommand>
{
    public BookAppointmentCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.ActId).NotEmpty();
        RuleFor(x => x.SlotId).NotEmpty();
        RuleFor(x => x.Start).NotEqual(default(DateTime));
        RuleFor(x => x.PaymentMode).Must(m => m is AppointmentPaymentMode.Online or AppointmentPaymentMode.OnSite).WithMessage("The payment mode must be 'online' or 'on_site'.");
        RuleFor(x => x.Type).Must(t => t is null || AppointmentKind.All.Contains(t)).WithMessage("The appointment type is unknown.");
    }
}
