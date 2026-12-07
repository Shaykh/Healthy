using System.Globalization;

namespace Healthy.Mobile.UI.Localization;

/// <summary>Convertit un code de langue (<c>fr</c>, <c>en</c>) en son nom affiché (<c>language.fr</c>).</summary>
public sealed class LanguageNameConverter : IValueConverter
{
    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string code ? UiLocalizer.Current.Get($"language.{code}") : value;

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
