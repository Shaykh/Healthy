using System.Text;

namespace Healthy.Compliance.Domain;

/// <summary>
/// Règles sur le fichier d'un justificatif (D5) : taille maximale, type reconnu par la <b>signature du contenu</b> (jamais par l'extension ni par le type déclaré)
/// et assainissement du nom de fichier affiché.
/// </summary>
public static class DocumentFileRules
{
    /// <summary>Taille maximale d'un justificatif : 10 Mo.</summary>
    public const long MaxSizeBytes = 10L * 1024 * 1024;

    /// <summary>Nombre d'octets de tête nécessaires à la reconnaissance du type.</summary>
    public const int SignatureLength = 8;

    /// <summary>Longueur maximale conservée pour le nom de fichier assaini.</summary>
    public const int MaxFileNameLength = 200;

    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-");
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Reconnaît PDF, JPEG ou PNG d'après les premiers octets ; <see langword="null"/> pour tout autre contenu.</summary>
    /// <param name="header">Premiers octets du fichier (au moins <see cref="SignatureLength"/> si le fichier est assez long).</param>
    /// <returns>Type MIME canonique, ou <see langword="null"/>.</returns>
    public static string? DetectContentType(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(Pdf))
            return "application/pdf";
        if (header.StartsWith(Png))
            return "image/png";
        if (header.StartsWith(Jpeg))
            return "image/jpeg";
        return null;
    }

    /// <summary>
    /// Assainit un nom de fichier : retire tout chemin, les caractères de contrôle et les séparateurs, remplace les caractères hors
    /// lettres, chiffres, point, tiret, tiret bas et espace par un tiret bas, tronque ; un nom vide devient <c>document</c>.
    /// </summary>
    /// <param name="fileName">Nom fourni par le client.</param>
    public static string SanitizeFileName(string? fileName)
    {
        var name = (fileName ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..].Trim();

        var builder = new StringBuilder(name.Length);
        foreach (var c in name)
            builder.Append(char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ' ' ? c : '_');

        var cleaned = builder.ToString().Trim().TrimStart('.');
        if (cleaned.Length > MaxFileNameLength)
            cleaned = cleaned[..MaxFileNameLength];
        return cleaned.Length == 0 ? "document" : cleaned;
    }
}
