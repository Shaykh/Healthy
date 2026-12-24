using System.Security.Cryptography;

namespace Healthy.Appointment.Domain.Booking;

/// <summary>Code court d'un rendez-vous (<c>RV-</c> et six caractères d'un alphabet sans ambiguïté : ni 0, O, 1, I), affiché au patient et à l'agenda. Unicité garantie par un index.</summary>
public static class AppointmentCode
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int Length = 6;

    /// <summary>Génère un code aléatoire.</summary>
    public static string Generate()
    {
        Span<char> chars = stackalloc char[Length];
        for (var i = 0; i < Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];

        return "RV-" + new string(chars);
    }
}
