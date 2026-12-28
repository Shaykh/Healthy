using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>Envoie la notification signée après un délai. L'envoi en attente est perdu à l'arrêt : le rattrapage le couvre.</summary>
public interface ISimulatorNotifier
{
    void Schedule(string providerReference, Guid merchantReference, TimeSpan delay);
}

public sealed class SimulatorNotifier(
    IHttpClientFactory clients, SimulatorOptions options, string secret, TimeProvider clock, ILogger<SimulatorNotifier> logger) : ISimulatorNotifier
{
    public const string HttpClientName = "payment-simulator";

    public void Schedule(string providerReference, Guid merchantReference, TimeSpan delay)
    {
        if (string.IsNullOrWhiteSpace(options.NotificationUrl))
            return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, clock);
                await SendAsync(providerReference, merchantReference, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The simulated notification of payment {PaymentId} could not be sent; the reconciliation will catch up.", merchantReference);
            }
        });
    }

    public async Task SendAsync(string providerReference, Guid merchantReference, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { providerReference, reference = merchantReference });
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var request = new HttpRequestMessage(HttpMethod.Post, options.NotificationUrl) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json") { CharSet = Encoding.UTF8.WebName };
        request.Headers.Add(WebhookSignature.TimestampHeader, timestamp);
        request.Headers.Add(WebhookSignature.SignatureHeader, WebhookSignature.Compute(secret, timestamp, body));

        using var response = await clients.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            logger.LogWarning("The simulated notification of payment {PaymentId} was answered with status {Status}.", merchantReference, (int)response.StatusCode);
    }
}
