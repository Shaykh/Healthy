namespace Healthy.Mobile.UI.Localization;

/// <summary>Extension de balisage : <c>{loc:Translate tab.home}</c> donne le texte de la clé dans la langue active.</summary>
[ContentProperty(nameof(Key))]
[AcceptEmptyServiceProvider]
public sealed class TranslateExtension : IMarkupExtension<string>
{
    /// <summary>Clé de ressource.</summary>
    public string Key { get; set; } = string.Empty;

    /// <inheritdoc />
    public string ProvideValue(IServiceProvider serviceProvider) => UiLocalizer.Current.Get(Key);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
