namespace Healthy.Gateway.Extensions;

/// <summary>
/// Route anonyme vers la page de paiement du simulateur de Payment, ajoutée seulement si <c>SimulatorCheckout:Enabled</c> vaut vrai (compose de développement et recette) ;
/// désactivée par défaut et jamais activée en Production.
/// </summary>
public static class SimulatorCheckoutRouteExtensions
{
    public const string EnabledKey = "SimulatorCheckout:Enabled";

    private const string Route = "ReverseProxy:Routes:simulator-checkout";

    public static void AddSimulatorCheckoutRoute(this ConfigurationManager configuration)
    {
        if (!configuration.GetValue<bool>(EnabledKey))
            return;

        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{Route}:ClusterId"] = "payment-api",
            [$"{Route}:AuthorizationPolicy"] = "anonymous",
            [$"{Route}:Match:Path"] = "/simulator/checkout/{reference}",
            [$"{Route}:Match:Methods:0"] = "GET"
        });
    }
}
