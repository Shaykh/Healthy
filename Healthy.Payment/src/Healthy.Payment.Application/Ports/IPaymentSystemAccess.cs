namespace Healthy.Payment.Application.Ports;

/// <summary>Motifs fermés de la portée système de Payment (figés par un test d'architecture) : lecture seule au-delà de l'établissement et du patient actifs.</summary>
public enum PaymentSystemReason
{
    /// <summary>Distinguer, à l'initiation, le rendez-vous d'autrui (404) de celui qui n'est pas encore connu (409).</summary>
    OwnershipCheck,

    /// <summary>Retrouver la transaction d'une notification signée.</summary>
    NotificationLookup,

    /// <summary>Retrouver les transactions à vérifier.</summary>
    Reconciliation,

    /// <summary>Retrouver les remboursements à suivre.</summary>
    RefundFollowUp,

    /// <summary>Retrouver les données d'un compte supprimé (D13).</summary>
    AccountDeletion
}

/// <summary>Portée système nommée : les écritures, elles, passent toujours par le contexte d'établissement de la ligne.</summary>
public interface IPaymentSystemAccess
{
    IDisposable Begin(PaymentSystemReason reason);
}
