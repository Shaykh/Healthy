using System.Globalization;

namespace Healthy.Mobile.UI.Localization;

/// <summary>
/// Convertisseur de liaison : une clé de ressource (texte) devient le texte dans la langue active ; une clé vide donne un texte vide.
/// Avec un <c>ConverterParameter</c>, celui-ci est un préfixe ajouté à la valeur (<c>gender.</c> + <c>female</c>), pour afficher les valeurs d'une liste.
/// </summary>
public sealed class TranslateKeyConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } key ? UiLocalizer.Current.Get(parameter is string prefix ? prefix + key : key) : string.Empty;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
