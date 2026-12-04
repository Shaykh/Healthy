using Healthy.Mobile.Core.Api;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

public class HealthyApiClientFactoryTests
{
    [Fact]
    public async Task Given_ConfiguredBaseUrl_When_CallingAGeneratedOperation_Then_RequestGoesToTheGatewayWithCorrelationHeader()
    {
        var inner = new StubHandler(body: """{"items":[]}""");
        var client = HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test:5160" }, inner);

        await client.Api.V1.Coverage.Catalog.GetAsync();

        inner.LastRequest!.RequestUri!.ToString().ShouldStartWith("http://gateway.test:5160/api/v1/coverage/catalog");
        inner.LastRequest.Headers.Contains(CorrelationIdHandler.HeaderName).ShouldBeTrue();
    }

    [Fact]
    public void Given_DefaultOptions_Then_BaseUrlIsNotEmptyAndSectionNameIsStable()
    {
        new HealthyApiOptions().BaseUrl.ShouldNotBeNullOrWhiteSpace();
        HealthyApiOptions.SectionName.ShouldBe("HealthyApi");
    }

    [Fact]
    public void Given_EmptyBaseUrl_When_Creating_Then_Throws()
    {
        Should.Throw<ArgumentException>(() => HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = " " }));
    }
}
