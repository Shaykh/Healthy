using System.Net;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Tests.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>REV-10-013 : le <c>HttpClient</c> du client Kiota et de la sonde de santé vient de <see cref="IHttpClientFactory"/> (D14).</summary>
public class HealthyApiHttpClientTests
{
    private sealed class Source : IAccessTokenSource
    {
        public string? AccessToken { get; set; } = "token-1";

        public DateTimeOffset? AccessTokenExpiresAt => null;

        public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private static ServiceProvider CreateProvider(HttpMessageHandler stub, string baseUrl = "http://gateway.test:5160")
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAccessTokenSource>(new Source());
        services.Configure<HealthyApiOptions>(o => o.BaseUrl = baseUrl);
        services.AddHealthyApiClient();
        services.AddHttpClient(HealthyApiClientFactory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stub);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Given_RegisteredClient_When_CallingAGeneratedOperation_Then_RequestUsesTheFactoryPipeline()
    {
        var stub = new StubHandler(body: """{"items":[]}""");
        using var provider = CreateProvider(stub);

        await provider.GetRequiredService<Healthy.Mobile.Core.Api.Generated.HealthyApiClient>().Api.V1.Coverage.Catalog.GetAsync();

        stub.LastRequest!.RequestUri!.ToString().ShouldStartWith("http://gateway.test:5160/api/v1/coverage/catalog");
        stub.LastRequest.Headers.Contains(CorrelationIdHandler.HeaderName).ShouldBeTrue();
        stub.LastRequest.Headers.Authorization!.ToString().ShouldBe("Bearer token-1");
    }

    [Fact]
    public void Given_RegisteredClient_When_CreatedByTheFactory_Then_ItHasTheGatewayBaseAddress()
    {
        using var provider = CreateProvider(new StubHandler());

        var factory = provider.GetRequiredService<IHttpClientFactory>();
        var first = factory.CreateClient(HealthyApiClientFactory.HttpClientName);
        var second = factory.CreateClient(HealthyApiClientFactory.HttpClientName);

        first.BaseAddress.ShouldBe(new Uri("http://gateway.test:5160/"));
        second.ShouldNotBeSameAs(first);
    }

    [Fact]
    public async Task Given_TwoCalls_When_UsingTheClientFromTheContainer_Then_CorrelationIdIsStableForTheSession()
    {
        var stub = new StubHandler();
        using var provider = CreateProvider(stub);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(HealthyApiClientFactory.HttpClientName);

        await client.GetAsync("health");
        var first = stub.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).Single();
        await client.GetAsync("health");
        var second = stub.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).Single();

        second.ShouldBe(first);
    }

    [Fact]
    public async Task Given_HealthyGateway_When_Checking_Then_TrueAndGetOnHealth()
    {
        var stub = new StubHandler(body: "Healthy", mediaType: "text/plain");
        using var provider = CreateProvider(stub);

        var healthy = await provider.GetRequiredService<IGatewayHealthChecker>().CheckAsync();

        healthy.ShouldBeTrue();
        stub.LastRequest!.Method.ShouldBe(HttpMethod.Get);
        stub.LastRequest.RequestUri!.ToString().ShouldBe("http://gateway.test:5160/health");
    }

    [Fact]
    public async Task Given_UnhealthyGateway_When_Checking_Then_False()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.ServiceUnavailable));

        (await provider.GetRequiredService<IGatewayHealthChecker>().CheckAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NetworkError_When_Checking_Then_FalseWithoutException()
    {
        using var provider = CreateProvider(new ThrowingHandler());

        (await provider.GetRequiredService<IGatewayHealthChecker>().CheckAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_RequestTimeout_When_Checking_Then_FalseWithoutException()
    {
        using var provider = CreateProvider(new ThrowingHandler(new TaskCanceledException("timeout")));

        (await provider.GetRequiredService<IGatewayHealthChecker>().CheckAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_CallerCancellation_When_Checking_Then_TheCancellationIsNotSwallowed()
    {
        using var provider = CreateProvider(new ThrowingHandler(new TaskCanceledException("cancelled")));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => provider.GetRequiredService<IGatewayHealthChecker>().CheckAsync(cts.Token));
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _exception;

        public ThrowingHandler(Exception? exception = null)
        {
            _exception = exception ?? new HttpRequestException("network down");
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw _exception;
    }

    [Fact]
    public async Task Given_ActiveEstablishmentRegistered_When_CallingTheApi_Then_TheEstablishmentHeaderIsPosted()
    {
        var clinic = ActiveEstablishmentTests.Clinic;
        var stub = new StubHandler(body: """{"items":[]}""");
        var services = new ServiceCollection();
        services.AddSingleton<IAccessTokenSource>(new ActiveEstablishmentTests.Tokens { AccessToken = ActiveEstablishmentTests.TokenFor((clinic, ["practitioner"])) });
        services.AddSingleton<Healthy.Mobile.Core.Establishments.IActiveEstablishmentStore>(new ActiveEstablishmentTests.MemoryStore());
        services.Configure<HealthyApiOptions>(o => o.BaseUrl = "http://gateway.test:5160");
        services.AddHealthyApiClient();
        services.AddActiveEstablishment();
        services.AddHttpClient(HealthyApiClientFactory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stub);
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<Healthy.Mobile.Core.Api.Generated.HealthyApiClient>().Api.V1.Coverage.Catalog.GetAsync();

        provider.GetRequiredService<Healthy.Mobile.Core.Establishments.IActiveEstablishment>().CurrentId.ShouldBe(clinic);
        stub.LastRequest!.Headers.GetValues("X-Establishment-Id").ShouldBe([clinic.ToString()]);
    }
}
