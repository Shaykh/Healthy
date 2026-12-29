using System.Diagnostics.Metrics;

namespace Healthy.Payment.Application;

/// <summary>Métriques <c>healthy.payment.*</c> (DAT § 14) : sans identité, référence ni numéro.</summary>
public sealed class PaymentMetrics : IDisposable
{
    public const string MeterName = "Healthy.Payment";

    private readonly Meter _meter = new(MeterName);
    private int _stalePending;
    private int _successNotApplied;

    public PaymentMetrics()
    {
        Initiated = _meter.CreateCounter<long>("healthy.payment.initiated", description: "Payments initiated.");
        Succeeded = _meter.CreateCounter<long>("healthy.payment.succeeded", description: "Payments verified as succeeded.");
        Failed = _meter.CreateCounter<long>("healthy.payment.failed", description: "Payments failed.");
        LateSuccess = _meter.CreateCounter<long>("healthy.payment.late_success", description: "Successes received for failed payments.");
        Refunded = _meter.CreateCounter<long>("healthy.payment.refunded", description: "Refunds completed.");
        RefundFailed = _meter.CreateCounter<long>("healthy.payment.refund_failed", description: "Refunds abandoned after the last attempt.");
        WebhookRejected = _meter.CreateCounter<long>("healthy.payment.webhook_rejected", description: "Notifications rejected.");
        VerificationMismatch = _meter.CreateCounter<long>("healthy.payment.verification_mismatch", description: "Provider answers not matching the payment.");
        _meter.CreateObservableGauge("healthy.payment.pending_stale", () => Volatile.Read(ref _stalePending), description: "Payments open for more than 30 minutes.");
        _meter.CreateObservableGauge(
            "healthy.payment.success_not_applied", () => Volatile.Read(ref _successNotApplied), description: "Collected payments neither applied nor fully refunded.");
    }

    public Meter Meter => _meter;

    public Counter<long> Initiated { get; }

    public Counter<long> Succeeded { get; }

    public Counter<long> Failed { get; }

    public Counter<long> LateSuccess { get; }

    public Counter<long> Refunded { get; }

    public Counter<long> RefundFailed { get; }

    public Counter<long> WebhookRejected { get; }

    public Counter<long> VerificationMismatch { get; }

    public void SetStalePending(int count) => Volatile.Write(ref _stalePending, count);

    public void SetSuccessNotApplied(int count) => Volatile.Write(ref _successNotApplied, count);

    public void Dispose() => _meter.Dispose();
}
