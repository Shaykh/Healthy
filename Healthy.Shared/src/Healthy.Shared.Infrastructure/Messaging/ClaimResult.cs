namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Résultat de <see cref="IProcessedMessageStore.TryClaimAsync"/> (REV-02-001). Distingue un message « en cours » d'un message « traité » :
/// seul un message traité peut être acquitté sans traitement, un message en cours doit être rendu au courtier pour être retenté.
/// </summary>
public enum ClaimResult
{
    /// <summary>Cette instance a obtenu le claim (insertion, ou reprise d'un claim ou d'un enregistrement expiré) : elle doit traiter le message.</summary>
    Claimed,

    /// <summary>
    /// Un claim non expiré existe et le message n'est pas marqué traité : une autre instance le traite, ou une instance a échoué avant
    /// <see cref="IProcessedMessageStore.MarkProcessedAsync"/> (crash). Le message ne doit <b>pas</b> être acquitté : il est retenté après un délai
    /// et reprend la main une fois le claim expiré.
    /// </summary>
    InProgress,

    /// <summary>Le message a déjà été traité avec succès (non expiré) : il est acquitté sans nouveau traitement.</summary>
    AlreadyProcessed
}
