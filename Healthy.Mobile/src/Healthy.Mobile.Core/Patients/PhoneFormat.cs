using System.Text.RegularExpressions;

namespace Healthy.Mobile.Core.Patients;

/// <summary>Format d'un numéro de téléphone saisi : E.164 ivoirien, <c>+225</c> suivi de 10 chiffres (RG-001), comme le contrôle du serveur.</summary>
public static partial class PhoneFormat
{
    /// <summary>Vrai si le numéro est au format <c>+225</c> suivi de 10 chiffres.</summary>
    public static bool IsValid(string? phone) => phone is not null && E164().IsMatch(phone.Trim());

    [GeneratedRegex(@"^\+225[0-9]{10}$")]
    private static partial Regex E164();
}
