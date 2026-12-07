namespace Healthy.Mobile.UI.Hosting;

/// <summary>Enregistrement des polices de la charte Vitalité (alias du README de <c>Healthy.DesignSystem</c>).</summary>
public static class HealthyDesignSystemExtensions
{
    /// <summary>Enregistre Lexend (titres), Atkinson Hyperlegible Next (texte) et Material Symbols Rounded (icônes) sous leurs alias.</summary>
    public static MauiAppBuilder UseHealthyDesignSystem(this MauiAppBuilder builder)
    {
        builder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("Lexend-Regular.ttf", "LexendRegular");
            fonts.AddFont("Lexend-Medium.ttf", "LexendMedium");
            fonts.AddFont("Lexend-SemiBold.ttf", "LexendSemiBold");
            fonts.AddFont("Lexend-Bold.ttf", "LexendBold");
            fonts.AddFont("AtkinsonHyperlegibleNext-Regular.ttf", "AtkinsonRegular");
            fonts.AddFont("AtkinsonHyperlegibleNext-Medium.ttf", "AtkinsonMedium");
            fonts.AddFont("AtkinsonHyperlegibleNext-Bold.ttf", "AtkinsonBold");
            fonts.AddFont("MaterialSymbolsRounded.ttf", "MaterialSymbolsRounded");
        });
        return builder;
    }
}
