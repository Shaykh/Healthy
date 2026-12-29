using FluentValidation;

namespace Healthy.Payment.Application.Commands.ReceivePaymentNotification;

/// <summary>La signature est contrôlée par le gestionnaire (code <c>payment.invalid_signature</c>).</summary>
public sealed class ReceivePaymentNotificationCommandValidator : AbstractValidator<ReceivePaymentNotificationCommand>
{
    public ReceivePaymentNotificationCommandValidator()
    {
        RuleFor(x => x.Body).NotNull();
    }
}
