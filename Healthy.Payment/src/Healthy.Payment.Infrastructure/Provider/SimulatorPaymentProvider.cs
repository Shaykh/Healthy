using System.Globalization;
using System.Text.Json;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;

namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>
/// Simulateur d'agrégateur (D2), <b>sans état en mémoire</b> : le scénario, l'instant et le montant se lisent dans la référence qu'il fabrique (sans numéro payeur), qui
/// survit donc à un redémarrage et à deux instances. Refusé en Production.
/// </summary>
public sealed class SimulatorPaymentProvider(SimulatorOptions options, ISimulatorNotifier notifier, string secret, TimeProvider clock) : IPaymentProvider
{
    private const string PaymentPrefix = "SIM";

    private const string RefundPrefix = "SIMR";

    public string Code => "simulator";

    public Task<ProviderInitiation> InitiateAsync(ProviderInitiationRequest request, CancellationToken cancellationToken = default)
    {
        var scenario = ScenarioOf(request.Channel, request.PayerPhone);
        var reference = string.Join('-', PaymentPrefix, (int)scenario, Millis(request.CreatedAt), request.AmountXof, request.PaymentId.ToString("N"));
        var redirect = request.Channel == PaymentChannel.Card ? $"{options.CheckoutBaseUrl.TrimEnd('/')}/{reference}" : null;

        TimeSpan? delay = scenario switch
        {
            SimulatorScenario.NoResponse or SimulatorScenario.NotificationLost => null,
            SimulatorScenario.LateSuccess => TimeSpan.FromSeconds(options.LateSuccessDelaySeconds),
            _ => TimeSpan.FromSeconds(options.SuccessDelaySeconds)
        };
        if (delay is { } wait)
            notifier.Schedule(reference, request.PaymentId, wait);

        return Task.FromResult(new ProviderInitiation(true, reference, redirect));
    }

    public Task<ProviderPaymentStatus> GetStatusAsync(ProviderPaymentLookup query, CancellationToken cancellationToken = default)
    {
        var parts = query.ProviderReference?.Split('-');
        if (parts is not { Length: 5 } || parts[0] != PaymentPrefix
            || !TryScenario(parts[1], out var scenario)
            || !long.TryParse(parts[2], CultureInfo.InvariantCulture, out var created)
            || !int.TryParse(parts[3], CultureInfo.InvariantCulture, out var amount)
            || !Guid.TryParseExact(parts[4], "N", out var merchant))
            return Task.FromResult(new ProviderPaymentStatus(ProviderState.Unknown));

        var elapsed = clock.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(created);
        var due = elapsed >= TimeSpan.FromSeconds(scenario == SimulatorScenario.LateSuccess ? options.LateSuccessDelaySeconds : options.SuccessDelaySeconds);
        var state = scenario switch
        {
            SimulatorScenario.NoResponse => ProviderState.Pending,
            _ when !due => ProviderState.Pending,
            SimulatorScenario.Refused => ProviderState.Failed,
            _ => ProviderState.Succeeded
        };
        return Task.FromResult(new ProviderPaymentStatus(
            state, query.ProviderReference, amount, merchant, state == ProviderState.Failed ? PaymentFailureReason.Declined : null));
    }

    public Task<ProviderRefundSubmission> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken = default)
    {
        var parts = request.PaymentProviderReference.Split('-');
        if (parts.Length != 5 || !TryScenario(parts[1], out var scenario))
            return Task.FromResult(new ProviderRefundSubmission(false, null));

        // Déterministe : la même référence marchande rend la même référence de remboursement.
        var reference = string.Join('-', RefundPrefix, (int)scenario, Millis(request.CreatedAt), request.MerchantReference.Replace('-', '_'));
        return Task.FromResult(new ProviderRefundSubmission(true, reference));
    }

    public Task<ProviderState> GetRefundStatusAsync(string refundReference, CancellationToken cancellationToken = default)
    {
        var parts = refundReference.Split('-');
        if (parts.Length != 4 || parts[0] != RefundPrefix || !TryScenario(parts[1], out var scenario)
            || !long.TryParse(parts[2], CultureInfo.InvariantCulture, out var created))
            return Task.FromResult(ProviderState.Unknown);

        if (clock.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(created) < TimeSpan.FromSeconds(options.RefundDelaySeconds))
            return Task.FromResult(ProviderState.Pending);
        return Task.FromResult(scenario == SimulatorScenario.RefundRefused ? ProviderState.Failed : ProviderState.Succeeded);
    }

    public WebhookVerification VerifyWebhook(string? signature, string? timestamp, ReadOnlyMemory<byte> body)
    {
        if (!WebhookSignature.Verify(secret, signature, timestamp, body.Span, clock.GetUtcNow()))
            return new WebhookVerification(WebhookOutcome.InvalidSignature);

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("providerReference", out var reference)
                || reference.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(reference.GetString()))
                return new WebhookVerification(WebhookOutcome.InvalidBody);

            Guid? merchant = root.TryGetProperty("reference", out var value) && value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var id) ? id : null;
            return new WebhookVerification(WebhookOutcome.Valid, reference.GetString(), merchant);
        }
        catch (JsonException)
        {
            return new WebhookVerification(WebhookOutcome.InvalidBody);
        }
    }

    private static SimulatorScenario ScenarioOf(PaymentChannel channel, string? phone)
    {
        if (channel == PaymentChannel.Card || phone is not { Length: >= 2 })
            return SimulatorScenario.Success;
        return int.TryParse(phone[^2..], CultureInfo.InvariantCulture, out var suffix) && Enum.IsDefined((SimulatorScenario)suffix)
            ? (SimulatorScenario)suffix
            : SimulatorScenario.Success;
    }

    private static bool TryScenario(string text, out SimulatorScenario scenario)
    {
        scenario = SimulatorScenario.Success;
        if (!int.TryParse(text, CultureInfo.InvariantCulture, out var value) || !Enum.IsDefined((SimulatorScenario)value))
            return false;
        scenario = (SimulatorScenario)value;
        return true;
    }

    private static long Millis(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
}
