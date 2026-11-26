using System.Text.Json;
using System.Text.Json.Serialization;

namespace Healthy.Staff.Api.Json;

/// <summary>
/// Convertisseur d'énumération tolérant en entrée : accepte l'entier (contrat historique) <b>et</b> le nom de la valeur
/// (casse libre, ex. « NonMedical »). La sortie reste un <b>entier</b> pour ne pas casser les clients existants (Dashboard compris).
/// Une chaîne inconnue lève <see cref="JsonException"/> (réponse 400) ; un entier hors plage est laissé au validateur (<c>IsInEnum</c>).
/// </summary>
/// <typeparam name="TEnum">Type de l'énumération.</typeparam>
public sealed class NumberOrStringEnumConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number when reader.TryGetInt32(out var number):
                return (TEnum)Enum.ToObject(typeof(TEnum), number);
            case JsonTokenType.String:
                var text = reader.GetString();
                // Une chaîne numérique (« 1 ») n'est pas un nom : seul un nom défini est accepté.
                if (!string.IsNullOrWhiteSpace(text) && !char.IsDigit(text.Trim()[0]) && Enum.TryParse<TEnum>(text.Trim(), ignoreCase: true, out var parsed)
                    && Enum.IsDefined(parsed))
                    return parsed;
                break;
        }

        throw new JsonException($"Value is not a valid {typeof(TEnum).Name}: use an integer or one of {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(Convert.ToInt32(value));
}
