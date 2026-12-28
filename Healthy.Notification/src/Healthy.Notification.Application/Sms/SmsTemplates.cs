using System.Globalization;
using System.Text;

namespace Healthy.Notification.Application.Sms;

/// <summary>
/// Gabarits de SMS en français (D8), versionnés par <see cref="Version"/> : toute modification de texte incrémente la version et figure à la note de réalisation.
/// Chaque texte est en <b>ASCII</b> (pas d'accent : encodage GSM 7 bits), de <see cref="MaxLength"/> caractères au plus, et ne contient aucune donnée de santé ni
/// numéro de téléphone. Aucun SMS de bienvenue.
/// </summary>
public static class SmsTemplates
{
    /// <summary>Version des gabarits.</summary>
    public const string Version = "3";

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

    /// <summary>Confirmation d'un rendez-vous (heure locale déjà calculée).</summary>
    public static string AppointmentConfirmed(string code, string practitioner, string site, DateTime localStart) =>
        Fit(practitioner, site, (p, s) => $"Seneya : RDV {code} confirme le {Day(localStart)} a {Hour(localStart)} avec {p}, {s}.");

    /// <summary>Rappel.</summary>
    public static string AppointmentReminder(string code, string practitioner, string site, DateTime localStart) =>
        Fit(practitioner, site, (p, s) => $"Seneya : rappel, RDV {code} le {Day(localStart)} a {Hour(localStart)} avec {p}, {s}.");

    /// <summary>Annulation.</summary>
    public static string AppointmentCancelled(string code, string practitioner, string site, DateTime localStart) =>
        Fit(practitioner, site, (p, s) => $"Seneya : RDV {code} du {Day(localStart)} a {Hour(localStart)} avec {p}, {s}, est annule.");

    /// <summary>Déplacement (nouvel horaire).</summary>
    public static string AppointmentRescheduled(string code, string practitioner, string site, DateTime localStart) =>
        Fit(practitioner, site, (p, s) => $"Seneya : RDV {code} deplace au {Day(localStart)} a {Hour(localStart)} avec {p}, {s}.");

    /// <summary>Offre d'un créneau libéré.</summary>
    public static string WaitlistOffer(string practitioner, string site, DateTime localStart, string offerUrl) =>
        Fit(practitioner, site, (p, s) => $"Seneya: creneau libre {localStart.ToString("dd/MM", CultureInfo.InvariantCulture)} {Hour(localStart)}, {p}, {s}. 30 min: {offerUrl}");

    /// <summary>
    /// Remboursement abouti (D12), texte selon la cause (<see cref="RefundCauses"/>) : ni acte, ni motif saisi, ni référence de paiement.
    /// </summary>
    public static string PaymentRefunded(string cause, string code, int amountXof)
    {
        var amount = Amount(amountXof);
        return cause switch
        {
            RefundCauses.Cancellation => $"Seneya : remboursement de {amount} FCFA effectue suite a l'annulation du RDV {code}.",
            RefundCauses.UnappliedPayment => $"Seneya : votre paiement pour le RDV {code} n'a pas pu etre applique. {amount} FCFA vous sont rembourses.",
            RefundCauses.Manual => $"Seneya : remboursement de {amount} FCFA effectue sur votre paiement du RDV {code}.",
            _ => throw new ArgumentOutOfRangeException(nameof(cause), cause, "Unknown refund cause.")
        };
    }

    /// <summary>Montant en FCFA, milliers séparés par une espace ASCII.</summary>
    private static string Amount(int amountXof) => amountXof.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');

    /// <summary>Jour du rendez-vous (année comprise).</summary>
    private static string Day(DateTime localStart) => localStart.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string Hour(DateTime localStart) => localStart.ToString("HH:mm", CultureInfo.InvariantCulture);

    private const int ShortSiteLength = 6;

    /// <summary>
    /// Rend un gabarit en un seul SMS : les noms sont translittérés en ASCII puis raccourcis (le site d'abord, jusqu'à six caractères, puis le plus long des deux) jusqu'à tenir en <see cref="MaxLength"/> caractères.
    /// Le code, la date, l'heure et le lien ne sont jamais coupés.
    /// </summary>
    private static string Fit(string practitioner, string site, Func<string, string, string> render)
    {
        var p = ToAscii(practitioner);
        var s = ToAscii(site);
        var text = render(p, s);
        while (text.Length > MaxLength && (p.Length > 0 || s.Length > 0))
        {
            if (s.Length > ShortSiteLength || s.Length > p.Length)
                s = s[..^1].TrimEnd();
            else
                p = p[..^1].TrimEnd();
            text = render(p, s);
        }

        return text;
    }

    /// <summary>Retire les accents et remplace tout caractère hors ASCII imprimable.</summary>
    private static string ToAscii(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Replace('’', '\'').Replace("œ", "oe", StringComparison.Ordinal).Replace("Œ", "Oe", StringComparison.Ordinal).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(c is >= ' ' and <= '~' ? c : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Suppression effective.</summary>
    public static string AccountDeleted() =>
        "Seneya : votre compte a ete supprime. Merci d'avoir utilise Seneya.";
}
