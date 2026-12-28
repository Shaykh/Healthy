using Healthy.Payment.Domain;

namespace Healthy.Payment.Application.Ports;

/// <summary>Demande d'initiation : <see cref="PaymentId"/> est la référence marchande ; le numéro n'est transmis qu'ici.</summary>
public sealed record ProviderInitiationRequest(Guid PaymentId, int AmountXof, PaymentChannel Channel, string? PayerPhone, DateTime CreatedAt)
{
    /// <summary>Le numéro payeur ne figure jamais dans un texte de diagnostic (D13).</summary>
    public override string ToString() => $"ProviderInitiationRequest {{ PaymentId = {PaymentId} }}";
}

/// <summary>Réponse de l'agrégateur à l'initiation : acceptée (référence) ou refusée (cause).</summary>
public sealed record ProviderInitiation(bool Accepted, string? ProviderReference, string? RedirectUrl, PaymentFailureReason? Reason = null);

public enum ProviderState
{
    /// <summary>Référence inconnue de l'agrégateur.</summary>
    Unknown,
    Pending,
    Succeeded,
    Failed
}

public sealed record ProviderPaymentLookup(Guid PaymentId, string? ProviderReference);

public sealed record ProviderPaymentStatus(
    ProviderState State, string? ProviderReference = null, int? AmountXof = null, Guid? MerchantReference = null, PaymentFailureReason? Reason = null);

/// <summary>Demande de remboursement : <see cref="MerchantReference"/> la rend idempotente côté agrégateur.</summary>
public sealed record ProviderRefundRequest(string MerchantReference, string PaymentProviderReference, int AmountXof, DateTime CreatedAt);

public sealed record ProviderRefundSubmission(bool Accepted, string? RefundReference);

public sealed record WebhookVerification(WebhookOutcome Outcome, string? ProviderReference = null, Guid? MerchantReference = null);

public enum WebhookOutcome
{
    Valid,
    InvalidSignature,
    InvalidBody
}

/// <summary>L'agrégateur n'a pas répondu (ni accord, ni refus) : la demande reste à vérifier.</summary>
public sealed class ProviderUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Port de l'agrégateur de paiement (DAT § 10). Aucun appel n'est fait dans une transaction de base de données. Un adaptateur par agrégateur ; le simulateur est le seul à l'itération 17.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>Code de l'agrégateur, segment de la route de notification.</summary>
    string Code { get; }

    Task<ProviderInitiation> InitiateAsync(ProviderInitiationRequest request, CancellationToken cancellationToken = default);

    Task<ProviderPaymentStatus> GetStatusAsync(ProviderPaymentLookup query, CancellationToken cancellationToken = default);

    Task<ProviderRefundSubmission> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken = default);

    Task<ProviderState> GetRefundStatusAsync(string refundReference, CancellationToken cancellationToken = default);

    /// <summary>Vérifie la signature et la fraîcheur sur le corps brut, à temps constant, puis lit la référence.</summary>
    WebhookVerification VerifyWebhook(string? signature, string? timestamp, ReadOnlyMemory<byte> body);
}
