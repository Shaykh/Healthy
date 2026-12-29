namespace Healthy.Notification.Application.Appointments;

/// <summary>
/// Textes des notifications de l'application sans SMS (itération 17, D12) : ni acte, ni motif, ni spécialité, ni référence de paiement. En ASCII, comme les textes repris des SMS.
/// </summary>
public static class AppMessages
{
    /// <summary>Paiement échoué.</summary>
    public static string PaymentFailed(string code) =>
        $"Seneya : le paiement du RDV {code} n'a pas abouti. Vous pouvez reessayer tant que le creneau est retenu.";

    /// <summary>Retenue échue sans paiement.</summary>
    public static string AppointmentExpired(string code) =>
        $"Seneya : le delai de paiement du RDV {code} est depasse, le creneau n'est plus retenu.";
}
