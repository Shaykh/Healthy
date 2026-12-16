using System.Net;
using System.Text;
using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

public class BearerTokenHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Source contrôlée : le rafraîchissement remplace le jeton par <c>fresh</c> (ou échoue).</summary>
    private sealed class Source : IAccessTokenSource
    {
        public string? AccessToken { get; set; }

        public DateTimeOffset? AccessTokenExpiresAt { get; set; }

        public bool RefreshSucceeds { get; set; } = true;

        public int RefreshCalls { get; private set; }

        public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default)
        {
            RefreshCalls++;
            if (RefreshSucceeds)
            {
                AccessToken = "fresh";
                AccessTokenExpiresAt = Now.AddMinutes(5);
            }

            return Task.FromResult(RefreshSucceeds);
        }
    }

    /// <summary>Gestionnaire terminal qui répond par la file de statuts et garde jetons et corps reçus.</summary>
    private sealed class Sequence : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _statuses;

        public Sequence(params HttpStatusCode[] statuses)
        {
            _statuses = new Queue<HttpStatusCode>(statuses);
        }

        public List<string?> Tokens { get; } = [];

        public List<string?> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Tokens.Add(request.Headers.Authorization?.Parameter);
            Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(_statuses.Count > 0 ? _statuses.Dequeue() : HttpStatusCode.OK) { RequestMessage = request };
        }
    }

    private static HttpClient Client(Source source, HttpMessageHandler inner) =>
        new(new BearerTokenHandler(source, new FixedTimeProvider(Now)) { InnerHandler = inner });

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

    [Fact]
    public async Task Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried()
    {
        var source = new Source { AccessToken = "old", AccessTokenExpiresAt = Now.AddSeconds(10) };
        var inner = new Sequence(HttpStatusCode.OK);

        var response = await Client(source, inner).GetAsync("http://gateway.test/api/v1/patients/me");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        source.RefreshCalls.ShouldBe(1);
        inner.Tokens.ShouldBe(["fresh"]);
    }

    [Fact]
    public async Task Given_Unauthorized_When_Sending_Then_RefreshedOnceAndReplayedWithBody()
    {
        var source = new Source { AccessToken = "old", AccessTokenExpiresAt = Now.AddMinutes(4) };
        var inner = new Sequence(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
        using var content = new StringContent("{\"a\":1}", Encoding.UTF8, "application/json");

        var response = await Client(source, inner).PostAsync("http://gateway.test/api/v1/consents", content);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        source.RefreshCalls.ShouldBe(1);
        inner.Tokens.ShouldBe(["old", "fresh"]);
        inner.Bodies.ShouldBe(["{\"a\":1}", "{\"a\":1}"]);
    }

    [Fact]
    public async Task Given_SecondUnauthorized_When_Sending_Then_NoThirdAttempt()
    {
        var source = new Source { AccessToken = "old", AccessTokenExpiresAt = Now.AddMinutes(4) };
        var inner = new Sequence(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.OK);

        var response = await Client(source, inner).GetAsync("http://gateway.test/api/v1/patients/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        source.RefreshCalls.ShouldBe(1);
        inner.Tokens.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ExpiredTokenAndUnauthorizedAnyway_When_Sending_Then_NoSecondRefresh()
    {
        var source = new Source { AccessToken = "old", AccessTokenExpiresAt = Now.AddSeconds(1) };
        var inner = new Sequence(HttpStatusCode.Unauthorized);

        var response = await Client(source, inner).GetAsync("http://gateway.test/api/v1/patients/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        source.RefreshCalls.ShouldBe(1);
        inner.Tokens.ShouldBe(["fresh"]);
    }

    [Fact]
    public async Task Given_RefreshRefused_When_Unauthorized_Then_OriginalResponseReturnedWithoutReplay()
    {
        var source = new Source { AccessToken = "old", RefreshSucceeds = false };
        var inner = new Sequence(HttpStatusCode.Unauthorized, HttpStatusCode.OK);

        var response = await Client(source, inner).GetAsync("http://gateway.test/api/v1/patients/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        source.RefreshCalls.ShouldBe(1);
        inner.Tokens.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ValidToken_When_Sending_Then_NoRefresh()
    {
        var source = new Source { AccessToken = "ok", AccessTokenExpiresAt = Now.AddMinutes(4) };
        var inner = new Sequence(HttpStatusCode.OK);

        await Client(source, inner).GetAsync("http://gateway.test/api/v1/patients/me");

        source.RefreshCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_NoAccessToken_When_Unauthorized_Then_NoRefreshAttempted()
    {
        var source = new Source();
        var inner = new Sequence(HttpStatusCode.Unauthorized);

        var response = await Client(source, inner).GetAsync("http://gateway.test/api/v1/consents/requirements");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        source.RefreshCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_RequestWithCustomHeaderAndOption_When_Replayed_Then_BothKeptAndContentTypeKept()
    {
        var source = new Source { AccessToken = "old", AccessTokenExpiresAt = Now.AddMinutes(4) };
        var inner = new Sequence(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://gateway.test/api/v1/consents")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "k-1");
        ((IDictionary<string, object?>)request.Options)["trace"] = "t";
        var seen = new List<(string? Key, string? Option, string? ContentType)>();
        var recorder = new RecordingHandler(inner, r => seen.Add((r.Headers.TryGetValues("Idempotency-Key", out var v) ? v.Single() : null,
            ((IDictionary<string, object?>)r.Options).TryGetValue("trace", out var o) ? o as string : null, r.Content?.Headers.ContentType?.MediaType)));

        using var client = new HttpClient(new BearerTokenHandler(source, new FixedTimeProvider(Now)) { InnerHandler = recorder });
        await client.SendAsync(request);

        seen.ShouldBe([("k-1", "t", "application/json"), ("k-1", "t", "application/json")]);
    }

    private sealed class RecordingHandler : DelegatingHandler
    {
        private readonly Action<HttpRequestMessage> _record;

        public RecordingHandler(HttpMessageHandler inner, Action<HttpRequestMessage> record)
            : base(inner)
        {
            _record = record;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _record(request);
            return base.SendAsync(request, cancellationToken);
        }
    }
}
