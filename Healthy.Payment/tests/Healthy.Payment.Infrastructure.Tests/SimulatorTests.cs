using System.Text;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Infrastructure.Provider;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Healthy.Payment.Infrastructure.Tests;

public class SimulatorTests
{
    private const string Secret = "test-secret";

    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RecordingNotifier : ISimulatorNotifier
    {
        public List<(string Reference, TimeSpan Delay)> Scheduled { get; } = [];

        public void Schedule(string providerReference, Guid merchantReference, TimeSpan delay) => Scheduled.Add((providerReference, delay));
    }

    private readonly FixedClock _clock = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly SimulatorOptions _options = new() { SuccessDelaySeconds = 5, LateSuccessDelaySeconds = 960, RefundDelaySeconds = 5 };

    private SimulatorPaymentProvider NewProvider() => new(_options, _notifier, Secret, _clock);

    private async Task<(string Reference, Guid PaymentId)> InitiateAsync(string phone, PaymentChannel channel = PaymentChannel.Orange)
    {
        var id = Guid.NewGuid();
        var result = await NewProvider().InitiateAsync(new ProviderInitiationRequest(id, 10_000, channel, phone, _clock.Now.UtcDateTime));
        return (result.ProviderReference!, id);
    }

    private Task<ProviderPaymentStatus> StatusAsync(string? reference, Guid id) => NewProvider().GetStatusAsync(new ProviderPaymentLookup(id, reference));

    [Theory]
    [InlineData("+2250700000010", ProviderState.Succeeded, 1)]
    [InlineData("+2250700000001", ProviderState.Failed, 1)]
    [InlineData("+2250700000002", ProviderState.Pending, 0)]
    [InlineData("+2250700000005", ProviderState.Succeeded, 0)]
    public async Task Given_PayerSuffix_When_TheDelayHasPassed_Then_TheScenarioApplies(string phone, ProviderState expected, int notifications)
    {
        var (reference, id) = await InitiateAsync(phone);
        (await StatusAsync(reference, id)).State.ShouldBe(ProviderState.Pending);

        _clock.Now = _clock.Now.AddSeconds(10);
        // Une instance neuve : aucun état en mémoire n'est nécessaire.
        var status = await StatusAsync(reference, id);

        status.State.ShouldBe(expected);
        status.AmountXof.ShouldBe(10_000);
        status.MerchantReference.ShouldBe(id);
        _notifier.Scheduled.Count.ShouldBe(notifications);
        reference.ShouldNotContain("070000");
    }

    [Fact]
    public async Task Given_LateSuccessScenario_When_BeforeTheLateDelay_Then_StillPending()
    {
        var (reference, id) = await InitiateAsync("+2250700000003");
        _clock.Now = _clock.Now.AddSeconds(900);
        (await StatusAsync(reference, id)).State.ShouldBe(ProviderState.Pending);

        _clock.Now = _clock.Now.AddSeconds(61);

        (await StatusAsync(reference, id)).State.ShouldBe(ProviderState.Succeeded);
        _notifier.Scheduled.Single().Delay.ShouldBe(TimeSpan.FromSeconds(960));
    }

    [Theory]
    [InlineData("+2250700000010", ProviderState.Succeeded)]
    [InlineData("+2250700000004", ProviderState.Failed)]
    public async Task Given_Refund_When_TheDelayHasPassed_Then_OnlyTheRefusalScenarioFailsAndTheReferenceIsIdempotent(string phone, ProviderState expected)
    {
        var (reference, _) = await InitiateAsync(phone);
        var request = new ProviderRefundRequest("abc-1", reference, 1_000, _clock.Now.UtcDateTime);
        var first = await NewProvider().RefundAsync(request);
        var second = await NewProvider().RefundAsync(request);

        second.RefundReference.ShouldBe(first.RefundReference);
        _clock.Now = _clock.Now.AddSeconds(10);

        (await NewProvider().GetRefundStatusAsync(first.RefundReference!)).ShouldBe(expected);
    }

    [Fact]
    public async Task Given_Card_When_Initiated_Then_ARedirectUrlOfTheConfiguredHost()
    {
        var result = await NewProvider().InitiateAsync(
            new ProviderInitiationRequest(Guid.NewGuid(), 10_000, PaymentChannel.Card, null, _clock.Now.UtcDateTime));

        new Uri(result.RedirectUrl!).Host.ShouldBe("localhost");
    }

    [Fact]
    public async Task Given_UnknownReference_When_Asked_Then_Unknown() =>
        (await StatusAsync(null, Guid.NewGuid())).State.ShouldBe(ProviderState.Unknown);

    private (string Signature, string Timestamp) Sign(byte[] body, TimeSpan skew = default, string secret = Secret)
    {
        var timestamp = (_clock.Now + skew).ToUnixTimeSeconds().ToString();
        return (WebhookSignature.Compute(secret, timestamp, body), timestamp);
    }

    [Theory]
    [InlineData(0, WebhookOutcome.Valid)]
    [InlineData(-300, WebhookOutcome.Valid)]
    [InlineData(300, WebhookOutcome.Valid)]
    [InlineData(-301, WebhookOutcome.InvalidSignature)]
    [InlineData(301, WebhookOutcome.InvalidSignature)]
    public void Given_SignedBody_When_Verified_Then_TheWindowIsFiveMinutes(int skewSeconds, WebhookOutcome expected)
    {
        var body = Encoding.UTF8.GetBytes("""{"providerReference":"SIM-x"}""");
        var (signature, timestamp) = Sign(body, TimeSpan.FromSeconds(skewSeconds));

        NewProvider().VerifyWebhook(signature, timestamp, body).Outcome.ShouldBe(expected);
    }

    [Fact]
    public void Given_AlteredBodyOrWrongSecretOrMissingHeader_When_Verified_Then_InvalidSignature()
    {
        var body = Encoding.UTF8.GetBytes("""{"providerReference":"SIM-x"}""");
        var (signature, timestamp) = Sign(body);
        var provider = NewProvider();

        provider.VerifyWebhook(signature, timestamp, Encoding.UTF8.GetBytes("""{"providerReference":"SIM-y"}""")).Outcome.ShouldBe(WebhookOutcome.InvalidSignature);
        provider.VerifyWebhook(Sign(body, secret: "other").Signature, timestamp, body).Outcome.ShouldBe(WebhookOutcome.InvalidSignature);
        provider.VerifyWebhook(null, timestamp, body).Outcome.ShouldBe(WebhookOutcome.InvalidSignature);
        provider.VerifyWebhook(signature, null, body).Outcome.ShouldBe(WebhookOutcome.InvalidSignature);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Given_SignedUnreadableBody_When_Verified_Then_InvalidBody(string text)
    {
        var body = Encoding.UTF8.GetBytes(text);
        var (signature, timestamp) = Sign(body);

        NewProvider().VerifyWebhook(signature, timestamp, body).Outcome.ShouldBe(WebhookOutcome.InvalidBody);
    }

    private static IConfiguration Configuration(string? provider, string? secret) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Payment:Provider"] = provider, ["Payment:Webhook:Secret"] = secret })
        .Build();

    private static readonly string StrongSecret = new('k', 40);

    [Theory]
    [InlineData("Simulator", null, false)]
    [InlineData("Simulator", "", false)]
    [InlineData("Unknown", "secret", false)]
    [InlineData(null, "secret", false)]
    public void Given_IncompleteConfiguration_When_Validated_Then_Refused(string? provider, string? secret, bool production) =>
        Should.Throw<InvalidOperationException>(() => PaymentConfigurationGuard.Validate(Configuration(provider, secret), production));

    [Fact]
    public void Given_Production_When_ValidatingTheSimulatorOrTheDefaultSecret_Then_Refused()
    {
        Should.Throw<InvalidOperationException>(() => PaymentConfigurationGuard.Validate(Configuration("Simulator", StrongSecret), true))
            .Message.ShouldContain("simulator");
        Should.Throw<InvalidOperationException>(() => PaymentConfigurationGuard.Validate(Configuration("Simulator", PaymentConfigurationGuard.DevelopmentSecret), true))
            .Message.ShouldContain("Secret");
        PaymentConfigurationGuard.Validate(Configuration("Simulator", PaymentConfigurationGuard.DevelopmentSecret), false).ShouldNotBeEmpty();
    }
}
