using System.Security.Cryptography;
using Healthy.Payment.Infrastructure.Provider;
using Healthy.Shared.Web.Idempotency;

namespace Healthy.Payment.Api;

/// <summary>
/// Clé d'empreinte d'idempotence de Payment (D13) : le corps d'une initiation porte le numéro payeur. Elle est dérivée du secret de notification, déjà
/// obligatoire, par un HMAC d'une étiquette fixe (séparation de domaine) : le secret lui-même n'est pas réutilisé comme clé.
/// </summary>
internal static class PaymentIdempotency
{
    public static IServiceCollection AddPaymentIdempotencyFingerprintKey(this IServiceCollection services)
    {
        services.AddOptions<IdempotencyOptions>().PostConfigure<IConfiguration>((options, configuration) =>
            options.FingerprintKey = HMACSHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(configuration[PaymentConfigurationGuard.SecretKey]!),
                "healthy.payment.idempotency-fingerprint.v1"u8));
        return services;
    }
}
