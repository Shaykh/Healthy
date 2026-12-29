using FluentValidation;

namespace Healthy.Payment.Application.Commands.ViewPlatformPayment;

public sealed class ViewPlatformPaymentCommandValidator : AbstractValidator<ViewPlatformPaymentCommand>
{
    public ViewPlatformPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}
