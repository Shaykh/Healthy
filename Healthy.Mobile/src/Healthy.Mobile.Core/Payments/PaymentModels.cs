namespace Healthy.Mobile.Core.Payments;

/// <summary>Canaux de paiement du contrat (<c>PaymentChannel</c>).</summary>
public static class PaymentChannels
{
    /// <summary>Orange Money.</summary>
    public const string Orange = "orange";

    /// <summary>MTN Mobile Money.</summary>
    public const string Mtn = "mtn";

    /// <summary>Moov Money.</summary>
    public const string Moov = "moov";

    /// <summary>Wave.</summary>
    public const string Wave = "wave";

    /// <summary>Carte, saisie uniquement sur la page de l'agrégateur.</summary>
    public const string Card = "card";

    /// <summary>Canaux proposés, dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<string> All { get; } = [Orange, Mtn, Moov, Wave, Card];
}

/// <summary>Statuts d'un paiement (<c>PaymentStatus</c>).</summary>
public static class PaymentStatuses
{
    /// <summary>Créé, pas encore confirmé par l'agrégateur.</summary>
    public const string Initiated = "initiated";

    /// <summary>En attente chez l'agrégateur.</summary>
    public const string Pending = "pending";

    /// <summary>Réussi.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>Échoué.</summary>
    public const string Failed = "failed";

    /// <summary>Remboursé en totalité.</summary>
    public const string Refunded = "refunded";
}

/// <summary>Paiement tel que l'affiche l'application ; aucune copie n'est mémorisée sur l'appareil.</summary>
public sealed record PaymentModel
{
    /// <summary>Identifiant.</summary>
    public Guid Id { get; init; }

    /// <summary>Rendez-vous payé.</summary>
    public Guid AppointmentId { get; init; }

    /// <summary>Code lisible du rendez-vous.</summary>
    public string AppointmentCode { get; init; } = string.Empty;

    /// <summary>Montant en francs CFA.</summary>
    public int AmountXof { get; init; }

    /// <summary>Canal.</summary>
    public string Channel { get; init; } = string.Empty;

    /// <summary>Statut.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>Cause fermée d'un échec.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Numéro payeur masqué (jamais le numéro complet).</summary>
    public string? PayerPhoneMasked { get; init; }

    /// <summary>Page de l'agrégateur, tant que la transaction est ouverte.</summary>
    public string? RedirectUrl { get; init; }

    /// <summary>Instant de création.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Cumul des remboursements aboutis.</summary>
    public int RefundedAmountXof { get; init; }

    /// <summary>Montant déjà remboursé ou en cours de remboursement (remboursements non échoués).</summary>
    public int ReservedRefundXof { get; init; }

    /// <summary>Vrai tant que le paiement attend une réponse.</summary>
    public bool IsOpen => Status is PaymentStatuses.Initiated or PaymentStatuses.Pending;
}

/// <summary>Page de paiements.</summary>
public sealed record PaymentListing(IReadOnlyList<PaymentModel> Items, int TotalCount);

/// <summary>Ouvre une page web dans le navigateur du système (jamais une vue intégrée : la carte se saisit chez l'agrégateur).</summary>
public interface IExternalBrowser
{
    /// <summary>Ouvre l'adresse.</summary>
    Task OpenAsync(Uri address);
}
