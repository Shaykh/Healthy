namespace Healthy.Payment.Api.Contracts;

/// <summary>Corps de <c>initiatePayment</c>.</summary>
public sealed record PaymentInitiationRequest(Guid? AppointmentId, string? Channel, string? PayerPhone)
{
    /// <summary>Le numéro du payeur n'est jamais écrit dans un journal.</summary>
    public override string ToString() => $"{nameof(PaymentInitiationRequest)} {{ AppointmentId = {AppointmentId}, Channel = {Channel} }}";
}

/// <summary>Corps de <c>refundPayment</c>.</summary>
public sealed record PaymentRefundRequest(int? AmountXof, string? Reason)
{
    /// <summary>Le motif saisi n'est jamais écrit dans un journal.</summary>
    public override string ToString() => $"{nameof(PaymentRefundRequest)} {{ AmountXof = {AmountXof} }}";
}
