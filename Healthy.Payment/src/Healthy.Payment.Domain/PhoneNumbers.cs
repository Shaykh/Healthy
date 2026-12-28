using System.Text.RegularExpressions;

namespace Healthy.Payment.Domain;

/// <summary>Numéro du payeur (D13) : contrôlé au format E.164 puis conservé masqué seulement.</summary>
public static partial class PhoneNumbers
{
    public static bool IsValid(string? phone) => phone is not null && E164().IsMatch(phone);

    /// <summary>Indicatif et deux derniers chiffres, le reste masqué.</summary>
    public static string Mask(string phone) => $"{phone[..4]}{new string('*', Math.Max(0, phone.Length - 6))}{phone[^2..]}";

    [GeneratedRegex(@"^\+[1-9]\d{7,14}\z")]
    private static partial Regex E164();
}
