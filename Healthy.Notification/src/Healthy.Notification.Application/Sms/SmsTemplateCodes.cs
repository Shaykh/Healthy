namespace Healthy.Notification.Application.Sms;

/// <summary>Codes des gabarits de SMS (clé d'idempotence avec l'événement et le destinataire).</summary>
public static class SmsTemplateCodes
{
    /// <summary>Changement de numéro, SMS envoyé à l'ancien numéro (RG-080).</summary>
    public const string PhoneChangedOld = "phone-changed-old";

    /// <summary>Changement de numéro, SMS envoyé au nouveau numéro (RG-080).</summary>
    public const string PhoneChangedNew = "phone-changed-new";

    /// <summary>Suppression du compte demandée : date d'effet et moyen d'annuler.</summary>
    public const string DeletionRequested = "deletion-requested";

    /// <summary>Suppression du compte effective.</summary>
    public const string AccountDeleted = "account-deleted";
}
