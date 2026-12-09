namespace Healthy.Notification.Application.Email;

/// <summary>Masquage d'une adresse e-mail pour les journaux : première lettre et domaine seulement.</summary>
public static class MaskedEmail
{
    /// <summary>Retourne <c>k***@domaine</c>, ou <c>***</c> si la valeur n'est pas une adresse.</summary>
    public static string Mask(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return "***";

        var at = address.IndexOf('@');
        return at < 1 ? "***" : $"{address[0]}***{address[at..]}";
    }
}
