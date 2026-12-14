using System.Text.RegularExpressions;

namespace Healthy.Patient.Domain.Accounts;

/// <summary>Règles sur les numéros de téléphone d'un compte patient (RG-001, RG-019).</summary>
public static partial class PhoneNumbers
{
    /// <summary>Indique si <paramref name="phone"/> est un numéro ivoirien au format E.164 : <c>+225</c> suivi de 10 chiffres (RG-001).</summary>
    public static bool IsValid(string? phone) => phone is not null && E164Pattern().IsMatch(phone);

    /// <summary>Masque un numéro sauf ses 2 derniers chiffres (RG-019), par exemple <c>+225********01</c> ; une valeur absente donne une chaîne vide.</summary>
    public static string Mask(string? phone)
    {
        if (string.IsNullOrEmpty(phone))
            return string.Empty;

        if (phone.Length <= 2)
            return new string('*', phone.Length);

        var visiblePrefix = phone.StartsWith("+225", StringComparison.Ordinal) ? 4 : 0;
        return string.Concat(phone.AsSpan(0, visiblePrefix), new string('*', phone.Length - visiblePrefix - 2), phone.AsSpan(phone.Length - 2));
    }

    [GeneratedRegex(@"^\+225[0-9]{10}$")]
    private static partial Regex E164Pattern();
}
