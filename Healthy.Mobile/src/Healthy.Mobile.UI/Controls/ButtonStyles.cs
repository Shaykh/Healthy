namespace Healthy.Mobile.UI.Controls;

/// <summary>
/// Styles des boutons de sélection (acte, créneau, établissement, vue, praticien) : le bouton choisi prend le style principal de la charte, les autres
/// le style secondaire (ANO-15-009). Le style principal est le style <b>implicite</b> de <c>Button</c> (sans clé) : <see langword="null"/> le rétablit.
/// <c>HyButton</c> est un style typographique ciblant <c>Label</c> : l'appliquer à un bouton fait planter l'application (InvalidCastException).
/// </summary>
public static class ButtonStyles
{
    /// <summary>Style d'un bouton de sélection : <see langword="null"/> (style principal implicite) s'il est choisi, <c>HySecondaryButton</c> sinon.</summary>
    /// <param name="chosen">Le bouton porte la sélection courante.</param>
    public static Style? Selection(bool chosen) => chosen ? null : ThemeColors.StyleOf("HySecondaryButton");
}
