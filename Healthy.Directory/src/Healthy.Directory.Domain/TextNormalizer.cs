using System.Globalization;
using System.Text;

namespace Healthy.Directory.Domain;

/// <summary>
/// Normalisation du texte de recherche (RG-023) : minuscules, sans accents, ponctuation remplacée par une espace. Appliquée aux textes indexés (projection)
/// et à la requête, de sorte que la comparaison ignore les accents sans fonction SQL non immuable.
/// </summary>
public static class TextNormalizer
{
    /// <summary>Texte normalisé ; chaîne vide pour une valeur vide.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var decomposed = text.Trim().ToLowerInvariant().Replace("œ", "oe", StringComparison.Ordinal).Replace("æ", "ae", StringComparison.Ordinal).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
