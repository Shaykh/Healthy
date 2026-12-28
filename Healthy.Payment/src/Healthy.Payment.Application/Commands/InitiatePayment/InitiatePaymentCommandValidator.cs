using FluentValidation;

namespace Healthy.Payment.Application.Commands.InitiatePayment;

/// <summary>Structure seulement ; canal et numéro sont contrôlés par le gestionnaire (code <c>payment.invalid_request</c>).</summary>
public sealed class InitiatePaymentCommandValidator : AbstractValidator<InitiatePaymentCommand>
{
    public InitiatePaymentCommandValidator()
    {
        RuleFor(x => x.PayerPhone).MaximumLength(32);
    }
}
