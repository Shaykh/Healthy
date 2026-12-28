using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Domain;

/// <summary>Codes <c>payment.*</c> (spécifications paiement § 4 bis).</summary>
public static class PaymentErrors
{
    public static Error InvalidRequest(string message) => Error.Validation("payment.invalid_request", message);

    public static Error InvalidQuery(string message) => Error.Validation("payment.invalid_query", message);

    public static Error InvalidRefund(string message) => Error.Validation("payment.invalid_refund", message);

    public static Error InvalidNotification() => Error.Validation("payment.invalid_notification", "The notification body cannot be read.");

    public static Error InvalidSignature() => Error.Unauthenticated("payment.invalid_signature", "The notification signature is missing, invalid or expired.");

    public static Error AppointmentNotFound() => new("payment.appointment_not_found", "The appointment was not found.", ErrorCategory.NotFound);

    public static Error PatientNotFound() => new("payment.patient_not_found", "The patient was not found.", ErrorCategory.NotFound);

    public static Error NotFound() => new("payment.not_found", "The payment was not found.", ErrorCategory.NotFound);

    public static Error UnknownProvider() => new("payment.unknown_provider", "The payment provider is unknown.", ErrorCategory.NotFound);

    public static Error AppointmentNotReady() => Error.Conflict("payment.appointment_not_ready", "The appointment is not yet known to the payment service; retry shortly.");

    public static Error AppointmentNotPayable() => Error.Conflict("payment.appointment_not_payable", "The appointment cannot be paid online.");

    public static Error AlreadyInProgress() => Error.Conflict("payment.already_in_progress", "A payment is already in progress for this appointment.");

    public static Error AlreadyPaid() => Error.Conflict("payment.already_paid", "The appointment is already paid.");

    public static Error NotRefundable() => Error.Conflict("payment.not_refundable", "The payment cannot be refunded.");

    public static Error RefundExceedsBalance() => Error.Conflict("payment.refund_exceeds_balance", "The amount exceeds the refundable balance.");
}
