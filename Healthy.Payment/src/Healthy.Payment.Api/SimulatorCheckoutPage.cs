using System.Text.RegularExpressions;
using Healthy.Payment.Infrastructure.Provider;

namespace Healthy.Payment.Api;

/// <summary>
/// Page de paiement du simulateur (<c>redirectUrl</c> d'un paiement par carte) : HTML statique, sans saisie, sans script, sans donnée de la transaction et sans effet ; le
/// paiement aboutit par la notification signée. Servie seulement quand le simulateur est actif, donc jamais en Production. Ce n'est pas une opération de l'API (hors contrat).
/// </summary>
public static partial class SimulatorCheckoutPage
{
    /// <summary>Gabarit de la route ; la référence est contrôlée mais jamais recopiée dans la page.</summary>
    public const string Route = "/simulator/checkout/{reference}";

    private const string Html = """
        <!DOCTYPE html>
        <html lang="fr">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Simulation de paiement</title>
        </head>
        <body>
        <main>
        <h1>Simulation de paiement</h1>
        <p><strong>Ceci est une simulation.</strong> Aucun argent n'est débité et aucune donnée de carte ni de téléphone n'est demandée.</p>
        <p>Vous pouvez fermer cette page et revenir à l'application : le résultat du paiement s'y affiche dans quelques instants.</p>
        <p lang="en">This is a payment simulation. No money is charged and no card or phone data is asked. You may close this page.</p>
        </main>
        </body>
        </html>
        """;

    /// <summary>Le simulateur est actif : fournisseur <c>Simulator</c> hors Production.</summary>
    public static bool IsServed(IConfiguration configuration, bool isProduction) =>
        !isProduction && string.Equals(configuration[PaymentConfigurationGuard.ProviderKey], PaymentConfigurationGuard.SimulatorProvider, StringComparison.OrdinalIgnoreCase);

    public static void MapSimulatorCheckoutPage(this WebApplication app)
    {
        if (!IsServed(app.Configuration, app.Environment.IsProduction()))
            return;

        app.MapGet(Route, (string reference, HttpContext context) =>
        {
            if (!ReferenceFormat().IsMatch(reference))
                return Results.NotFound();

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Content(Html, "text/html; charset=utf-8");
        }).AllowAnonymous().ExcludeFromDescription();
    }

    /// <summary>Forme de la référence fabriquée par le simulateur.</summary>
    [GeneratedRegex(@"\ASIM-[0-5]-\d{1,19}-\d{1,10}-[0-9a-f]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceFormat();
}
