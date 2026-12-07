using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

public class BearerTokenHandlerTests
{
    private sealed class Source : IAccessTokenSource
    {
        public string? AccessToken { get; set; }
    }

    [Fact]
    public async Task Given_AccessToken_When_SendingARequest_Then_BearerHeaderIsAdded()
    {
        var inner = new StubHandler();
        var client = new HttpClient(new BearerTokenHandler(new Source { AccessToken = "abc" }) { InnerHandler = inner });

        await client.GetAsync("http://gateway.test/health");

        inner.LastRequest!.Headers.Authorization!.ToString().ShouldBe("Bearer abc");
    }

    [Fact]
    public async Task Given_NoAccessToken_When_SendingARequest_Then_NoAuthorizationHeader()
    {
        var inner = new StubHandler();
        var client = new HttpClient(new BearerTokenHandler(new Source()) { InnerHandler = inner });

        await client.GetAsync("http://gateway.test/health");

        inner.LastRequest!.Headers.Authorization.ShouldBeNull();
    }
}
