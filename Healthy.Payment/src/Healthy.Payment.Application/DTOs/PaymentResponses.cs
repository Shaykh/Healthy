using System.Text.Json.Serialization;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;

namespace Healthy.Payment.Application.DTOs;

/// <summary>Remboursement (schéma <c>Refund</c>) ; <see cref="Reason"/> n'est rendu qu'aux rôles de l'établissement actif.</summary>
public sealed record RefundResponse(
    Guid Id, Guid PaymentId, int AmountXof, string Status, string Cause,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason,
    DateTime CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? CompletedAt);

/// <summary>Paiement (schéma <c>Payment</c>) ; <see cref="RedirectUrl"/> n'est rendue qu'au patient, transaction ouverte.</summary>
public sealed record PaymentResponse(
    Guid Id, Guid AppointmentId, string AppointmentCode, Guid PatientId, int AmountXof, string Channel, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FailureReason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerPhoneMasked,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ProviderReference,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RedirectUrl,
    DateTime CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? CompletedAt,
    int RefundedAmountXof, IReadOnlyList<RefundResponse> Refunds);

public sealed record PagedPaymentsResponse(IReadOnlyList<PaymentResponse> Items, int Page, int PageSize, int TotalCount);

/// <summary>Paiement vu par la supervision (schéma <c>PlatformPayment</c>) : ni <c>redirectUrl</c> ni motif.</summary>
public record PlatformPaymentResponse(
    Guid Id, Guid AppointmentId, string AppointmentCode, Guid PatientId, int AmountXof, string Channel, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FailureReason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerPhoneMasked,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ProviderReference,
    DateTime CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? CompletedAt,
    int RefundedAmountXof, IReadOnlyList<RefundResponse> Refunds, Guid EstablishmentId, string Provider, int ProviderFeeXof, int PlatformCommissionXof,
    IReadOnlyList<string> Alerts);

public sealed record PagedPlatformPaymentsResponse(IReadOnlyList<PlatformPaymentResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record PaymentTransitionResponse(
    string Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FromStatus,
    string ToStatus, string Source, DateTime OccurredAt);

public sealed record PlatformPaymentDetailResponse(
    Guid Id, Guid AppointmentId, string AppointmentCode, Guid PatientId, int AmountXof, string Channel, string Status,
    string? FailureReason, string? PayerPhoneMasked, string? ProviderReference, DateTime CreatedAt, DateTime? CompletedAt,
    int RefundedAmountXof, IReadOnlyList<RefundResponse> Refunds, Guid EstablishmentId, string Provider, int ProviderFeeXof, int PlatformCommissionXof,
    IReadOnlyList<string> Alerts, IReadOnlyList<PaymentTransitionResponse> Transitions)
    : PlatformPaymentResponse(Id, AppointmentId, AppointmentCode, PatientId, AmountXof, Channel, Status, FailureReason, PayerPhoneMasked, ProviderReference,
        CreatedAt, CompletedAt, RefundedAmountXof, Refunds, EstablishmentId, Provider, ProviderFeeXof, PlatformCommissionXof, Alerts);

/// <summary>Qui lit un paiement : le patient (ou son responsable) ou l'établissement. Commande les champs réservés.</summary>
public enum PaymentAudience
{
    Patient,
    Establishment
}

public static class PaymentMappings
{
    public static RefundResponse ToResponse(this Refund refund, PaymentAudience audience) => new(
        refund.Id, refund.PaymentId, refund.AmountXof, refund.Status.ToWire(), refund.Cause.ToWire(),
        audience == PaymentAudience.Establishment ? refund.Reason : null, refund.CreatedAt, refund.CompletedAt);

    public static PaymentResponse ToResponse(this PaymentTransaction payment, IEnumerable<Refund> refunds, PaymentAudience audience) => new(
        payment.Id, payment.AppointmentId, payment.AppointmentCode, payment.PatientId, payment.AmountXof, payment.Channel.ToWire(), payment.Status.ToWire(),
        payment.FailureReason?.ToWire(), payment.PayerPhoneMasked, payment.ProviderReference,
        audience == PaymentAudience.Patient && payment.IsOpen ? payment.RedirectUrl : null,
        payment.CreatedAt, payment.CompletedAt, payment.RefundedAmountXof,
        refunds.Where(r => r.PaymentId == payment.Id).OrderBy(r => r.CreatedAt).Select(r => r.ToResponse(audience)).ToList());

    public static string ToWire(this PaymentAlert alert) => alert switch
    {
        PaymentAlert.PendingTooLong => "pending_too_long",
        PaymentAlert.RefundFailed => "refund_failed",
        PaymentAlert.RefundPendingTooLong => "refund_pending_too_long",
        _ => "success_not_applied"
    };

    public static RefundResponse ToResponse(this SupervisedRefund refund) => new(
        refund.Id, refund.PaymentId, refund.AmountXof, refund.Status.ToWire(), refund.Cause.ToWire(), null, refund.CreatedAt, refund.CompletedAt);

    public static PlatformPaymentResponse ToResponse(this SupervisedPayment p) => new(
        p.Id, p.AppointmentId, p.AppointmentCode, p.PatientId, p.AmountXof, p.Channel.ToWire(), p.Status.ToWire(), p.FailureReason?.ToWire(), p.PayerPhoneMasked,
        p.ProviderReference, p.CreatedAt, p.CompletedAt, p.RefundedAmountXof, p.Refunds.Select(r => r.ToResponse()).ToList(), p.EstablishmentId, p.Provider,
        p.ProviderFeeXof, p.PlatformCommissionXof, p.Alerts.Select(ToWire).ToList());
}
