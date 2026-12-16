using System.Globalization;

namespace Healthy.Notification.Application.Sms;

/// <summary>
/// Gabarits de SMS en français (D8), versionnés par <see cref="Version"/> : toute modification de texte incrémente la version et figure à la note de réalisation.
/// Chaque texte est en <b>ASCII</b> (pas d'accent : encodage GSM 7 bits), de <see cref="MaxLength"/> caractères au plus, et ne contient aucune donnée de santé ni
/// numéro de téléphone. Aucun SMS de bienvenue.
/// </summary>
public static class SmsTemplates
{
    /// <summary>Version des gabarits.</summary>
    public const string Version = "1";

    /// <summary>Longueur maximale d'un texte (un seul SMS).</summary>
    public const int MaxLength = 160;

    /// <summary>Changement de numéro, destiné à l'ancien numéro.</summary>
    public static string PhoneChangedOld() =>
        "Seneya : le numero de telephone de votre compte a ete modifie. Si vous n'etes pas a l'origine de ce changement, contactez le support.";

    /// <summary>Changement de numéro, destiné au nouveau numéro.</summary>
    public static string PhoneChangedNew() =>
        "Seneya : ce numero est desormais celui de votre compte. Connectez-vous avec ce numero.";

    /// <summary>Suppression demandée : date d'effet et moyen d'annuler (se reconnecter avant cette date).</summary>
    public static string DeletionRequested(DateTime effectiveAt) =>
        $"Seneya : la suppression de votre compte est effective le {effectiveAt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}. Pour l'annuler, reconnectez-vous avant cette date.";

    /// <summary>Suppression effective.</summary>
    public static string AccountDeleted() =>
        "Seneya : votre compte a ete supprime. Merci d'avoir utilise Seneya.";
}
