using Microsoft.Extensions.Configuration;

namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>Gardes de démarrage (D2, D7) : le secret de notification est obligatoire, et ni le simulateur ni le secret de développement ne sont admis en Production.</summary>
public static class PaymentConfigurationGuard
{
    public const string ProviderKey = "Payment:Provider";

    public const string SecretKey = "Payment:Webhook:Secret";

    public const string SimulatorProvider = "Simulator";

    public const string DevelopmentSecret = "healthy-payment-webhook-dev-secret";

    public static string Validate(IConfiguration configuration, bool isProduction)
    {
        var secret = configuration[SecretKey];
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException($"{SecretKey} is required.");
        if (isProduction && (secret == DevelopmentSecret || secret.Length < 32))
            throw new InvalidOperationException($"{SecretKey} must not be the default or a short secret in Production.");

        var provider = configuration[ProviderKey];
        if (!string.Equals(provider, SimulatorProvider, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{ProviderKey} must be '{SimulatorProvider}': no other provider adapter exists yet.");
        if (isProduction)
            throw new InvalidOperationException("The payment simulator is not allowed in Production.");

        return secret;
    }
}
