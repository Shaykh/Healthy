using System.Collections;
using System.Globalization;

namespace Healthy.Mobile.Patient.Controls;

/// <summary>Convertisseur de liaison : une liste de textes devient une ligne « a, b, c » (spécialités d'un résultat).</summary>
public sealed class JoinConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IEnumerable items ? string.Join(", ", items.Cast<object>().Select(i => i.ToString())) : string.Empty;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Convertisseur de liaison : vrai si la valeur est renseignée (nombre non nul, texte non vide, objet présent).</summary>
public sealed class HasValueConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        null => false,
        string text => text.Length > 0,
        int number => number > 0,
        _ => true,
    };

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Convertisseur de liaison : inverse un booléen.</summary>
public sealed class InvertBoolConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
