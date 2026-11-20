namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Entité de l'idempotence durable : enregistre les identifiants de messages en cours de traitement (claim) ou traités avec succès.
/// À ajouter à un DbContext qui implémente <see cref="IProcessedMessageStoreDbContext"/> pour que les livraisons en double
/// (même <c>MessageId</c>) soient dédupliquées entre redémarrages et entre instances.
/// </summary>
public sealed class ProcessedIntegrationMessage
{
    /// <summary>
    /// Identifiant stable du message (<c>MessageId</c> AMQP, ou hachage du corps à défaut). Clé primaire.
    /// </summary>
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// Quand le message a été marqué traité (UTC). <b>Nul tant que le message est « en cours »</b> (claim posé, gestionnaire pas encore réussi) :
    /// c'est ce qui distingue « en cours » de « traité » (REV-02-001).
    /// </summary>
    public DateTime? ProcessedAtUtc { get; set; }

    /// <summary>
    /// Quand cet enregistrement peut être supprimé (UTC). Au-delà, le message pourrait être traité de nouveau.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }
}
