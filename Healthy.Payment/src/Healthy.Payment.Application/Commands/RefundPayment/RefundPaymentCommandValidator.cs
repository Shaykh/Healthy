using FluentValidation;

namespace Healthy.Payment.Application.Commands.RefundPayment;

/// <summary>Structure seulement ; montant et motif sont contrôlés par le gestionnaire (code <c>payment.invalid_refund</c>).</summary>
public sealed class RefundPaymentCommandValidator : AbstractValidator<RefundPaymentCommand>
{
    public RefundPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}
