namespace Healthy.Shared.IntegrationEvents.Notification;

/// <summary>
/// Publié (<c>notification.delivery-failed</c>) après le troisième essai infructueux d'envoi (itération 16, D11), pour la supervision ; aucun consommateur au MVP.
/// <b>Aucun numéro de téléphone, motif, texte de SMS ni message du fournisseur</b> : <see cref="ReasonCode"/> est un code fermé.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record NotificationDeliveryFailedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de l'envoi planifié.</summary>
    public Guid NotificationId { get; init; }

    /// <summary>Canal (<c>sms</c>).</summary>
    public string Channel { get; init; } = string.Empty;

    /// <summary>Code : <c>provider_error</c>, <c>invalid_recipient</c>, <c>timeout</c> ou <c>unknown</c>.</summary>
    public string ReasonCode { get; init; } = string.Empty;
}
