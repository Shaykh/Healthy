using Healthy.Mobile.Core.Api;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

public class CorrelationIdHandlerTests
{
    [Fact]
    public async Task Given_RequestWithoutCorrelationId_When_Sent_Then_HeaderIsAdded()
    {
        var inner = new StubHandler();
        using var client = new HttpClient(new CorrelationIdHandler("corr-1") { InnerHandler = inner });

        await client.GetAsync("http://localhost/api/v1/ping");

        inner.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).ShouldBe(["corr-1"]);
    }

    [Fact]
    public async Task Given_RequestAlreadyCarryingAHeader_When_Sent_Then_ItIsKept()
    {
        var inner = new StubHandler();
        using var client = new HttpClient(new CorrelationIdHandler("generated") { InnerHandler = inner });
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/api/v1/ping");
        request.Headers.Add(CorrelationIdHandler.HeaderName, "caller");

        await client.SendAsync(request);

        inner.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).ShouldBe(["caller"]);
    }

    [Fact]
    public async Task Given_NoExplicitId_When_SentTwice_Then_TheSameGeneratedIdIsUsed()
    {
        var inner = new StubHandler();
        using var client = new HttpClient(new CorrelationIdHandler { InnerHandler = inner });

        await client.GetAsync("http://localhost/a");
        var first = inner.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).Single();
        await client.GetAsync("http://localhost/b");
        var second = inner.LastRequest!.Headers.GetValues(CorrelationIdHandler.HeaderName).Single();

        first.ShouldNotBeNullOrWhiteSpace();
        second.ShouldBe(first);
    }

    [Fact]
    public void Given_HeaderName_Then_ItMatchesTheWebClients()
    {
        CorrelationIdHandler.HeaderName.ShouldBe("X-Correlation-ID");
    }
}
