using System.Security.Cryptography;
using System.Text;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Identifiant déterministe d'un créneau libre (D3) : UUID version 5 (RFC 9562) de (praticien, site, acte, début UTC). Le serveur le recalcule à la
/// réservation (itération 16) : aucun créneau libre n'est stocké.
/// </summary>
public static class SlotId
{
    /// <summary>Espace de noms fixe des identifiants de créneaux.</summary>
    public static readonly Guid Namespace = new("6f1d3c52-7a4e-5b0e-9c2d-1e8f4a7b3d60");

    /// <summary>Calcule l'identifiant du créneau.</summary>
    public static Guid Create(Guid professionalId, Guid siteId, Guid actId, DateTime startUtc)
    {
        var name = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{professionalId:N}|{siteId:N}|{actId:N}|{startUtc.ToUniversalTime():yyyyMMddTHHmmssZ}");
        var namespaceBytes = Namespace.ToByteArray(bigEndian: true);
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var input = new byte[namespaceBytes.Length + nameBytes.Length];
        namespaceBytes.CopyTo(input, 0);
        nameBytes.CopyTo(input, namespaceBytes.Length);

        var hash = SHA1.HashData(input);
        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
