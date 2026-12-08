using System.Globalization;

namespace Healthy.Mobile.UI.Localization;

/// <summary>Convertisseur de liaison : une clé de ressource (texte) devient le texte dans la langue active ; une clé vide donne un texte vide.</summary>
public sealed class TranslateKeyConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } key ? UiLocalizer.Current.Get(key) : string.Empty;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
