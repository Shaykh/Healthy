namespace Healthy.Notification.Application.Sms;

/// <summary>Masquage d'un numéro de téléphone pour les journaux et le journal des SMS : les deux derniers chiffres seulement.</summary>
public static class MaskedPhone
{
    /// <summary>Retourne <c>+***89</c>, ou <c>***</c> si la valeur ne contient pas au moins quatre chiffres.</summary>
    public static string Mask(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return "***";

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length < 4 ? "***" : $"+***{digits[^2..]}";
    }
}
