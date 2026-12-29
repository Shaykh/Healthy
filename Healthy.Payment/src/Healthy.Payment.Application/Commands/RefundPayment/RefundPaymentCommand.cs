using Healthy.Payment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.RefundPayment;

/// <summary>Remboursement manuel (<c>refundPayment</c>, US-068, D11).</summary>
public sealed record RefundPaymentCommand(Guid PaymentId, int? AmountXof, string? Reason) : ICommand<Result<RefundResponse>>
{
    /// <summary>Le motif saisi ne figure jamais dans un texte de diagnostic (D11).</summary>
    public override string ToString() => $"RefundPaymentCommand {{ PaymentId = {PaymentId} }}";
}
