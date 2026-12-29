using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Web.Tests.Idempotency;

/// <summary>
/// Task 10 (D8, CT-09-009) : le filtre <c>[Idempotent]</c> sur un hôte réel avec une action annotée : rejeu identique, corps différent, concurrence,
/// clé absente ou invalide, isolation entre utilisateurs, expiration, libération de la clé après un 5xx ou une exception.
/// </summary>
public sealed class IdempotencyFilterTests
{
    private const string Route = "/idempotency-probe/orders";

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }

    /// <summary>Compteurs et verrous partagés par l'action de test.</summary>
    public sealed class ProbeState
    {
        private int _executions;

        public int Executions => _executions;

        public int NextExecution() => Interlocked.Increment(ref _executions);

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed record OrderRequest(string Mode, string Label);

    private sealed class ProbeTypesPart : ApplicationPart, IApplicationPartTypeProvider
    {
        public override string Name => nameof(ProbeTypesPart);

        public IEnumerable<TypeInfo> Types => [typeof(IdempotencyProbeController).GetTypeInfo()];
    }

    private sealed class Host : IAsyncDisposable
    {
        public required WebApplication App { get; init; }

        public required HttpClient Client { get; init; }

        public required ProbeState State { get; init; }

        public required ManualTimeProvider Time { get; init; }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }

    private static async Task<Host> StartAsync(IDictionary<string, string?>? settings = null, Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);
        var time = new ManualTimeProvider();
        var state = new ProbeState();
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddSingleton(state);
        builder.Services.AddCorrelationId();
        builder.Services
            .AddControllers(options => options.Filters.Add<ProblemDetailsEnrichmentFilter>())
            .ConfigureApplicationPartManager(manager =>
            {
                manager.ApplicationParts.Clear();
                manager.ApplicationParts.Add(new ProbeTypesPart());
            });
        configureServices?.Invoke(builder.Services);
        builder.Services.AddIdempotency(builder.Configuration);
        var app = builder.Build();
        app.UseCorrelationId();
        app.Use((context, next) =>
        {
            // Établissement actif simulé par l'en-tête de test (la résolution réelle est couverte par EstablishmentContextMiddlewareTests).
            Guid? establishmentId = context.Request.Headers.TryGetValue("X-Test-Establishment", out var value) ? Guid.Parse(value.ToString()) : null;
            using (context.RequestServices.GetRequiredService<IEstablishmentContextAccessor>().Use(establishmentId))
                return next();
        });
        app.Use((context, next) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-User", out var user))
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.ToString())], "test"));
            return next();
        });
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new Host { App = app, Client = new HttpClient { BaseAddress = new Uri(address) }, State = state, Time = time };
    }

    /// <summary>Magasin qui retient les empreintes présentées, sans rien mémoriser d'autre.</summary>
    private sealed class FingerprintRecorder : IIdempotencyStore
    {
        public List<string> Fingerprints { get; } = [];

        public Task<IdempotencyReservation> TryReserveAsync(string key, string fingerprint, TimeSpan reservationTtl, CancellationToken cancellationToken = default)
        {
            Fingerprints.Add(fingerprint);
            return Task.FromResult(new IdempotencyReservation(IdempotencyOutcome.Reserved, "token"));
        }

        public Task CompleteAsync(string key, string token, IdempotentResponse response, TimeSpan retention, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ReleaseAsync(string key, string token, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static async Task<string> FingerprintWithAsync(byte[]? fingerprintKey)
    {
        var recorder = new FingerprintRecorder();
        await using var host = await StartAsync(configureServices: services =>
        {
            services.AddSingleton<IIdempotencyStore>(recorder);
            services.PostConfigure<IdempotencyOptions>(options => options.FingerprintKey = fingerprintKey);
        });
        await host.Client.SendAsync(Post(NewKey(), new OrderRequest("ok", "+2250700000000")));
        return recorder.Fingerprints.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Given_AFingerprintKey_When_TheSameBodyIsSent_Then_TheFingerprintDependsOnTheKey()
    {
        var first = await FingerprintWithAsync("first-secret"u8.ToArray());
        var again = await FingerprintWithAsync("first-secret"u8.ToArray());
        var other = await FingerprintWithAsync("other-secret"u8.ToArray());
        var unkeyed = await FingerprintWithAsync(null);

        again.ShouldBe(first);
        other.ShouldNotBe(first);
        unkeyed.ShouldNotBe(first);
    }

    [Fact]
    public async Task Given_NoFingerprintKey_When_ABodyIsSent_Then_TheFingerprintIsItsSha256()
    {
        var body = JsonSerializer.Serialize(new OrderRequest("ok", "+2250700000000"));

        (await FingerprintWithAsync(null)).ShouldBe(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(body))));
    }

    private static HttpRequestMessage Post(string? key, object body, string user = "alice", string route = Route, Guid? establishmentId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        if (key is not null)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        request.Headers.Add("X-Test-User", user);
        if (establishmentId is not null)
            request.Headers.Add("X-Test-Establishment", establishmentId.Value.ToString());
        return request;
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement.Clone();
        problem.GetProperty("code").GetString().ShouldBe(code);
        problem.TryGetProperty("category", out _).ShouldBeTrue();
        return problem;
    }

    [Fact]
    public async Task Given_SameKeyAndSameBody_When_Replayed_Then_SameResponseAndSingleExecution()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("ok", "first");

        var first = await host.Client.SendAsync(Post(key, body));
        var second = await host.Client.SendAsync(Post(key, body));

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await second.Content.ReadAsStringAsync()).ShouldBe(await first.Content.ReadAsStringAsync());
        second.Headers.Location.ShouldBe(first.Headers.Location);
        second.Headers.GetValues("Idempotency-Replayed").ShouldBe(["true"]);
        first.Headers.Contains("Idempotency-Replayed").ShouldBeFalse();
        host.State.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task Given_SameKeyAndDifferentBody_When_Sent_Then_422KeyReusedWithoutExecution()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        await host.Client.SendAsync(Post(key, new OrderRequest("ok", "first")));

        var response = await host.Client.SendAsync(Post(key, new OrderRequest("ok", "other")));

        var problem = await ProblemAsync(response, HttpStatusCode.UnprocessableEntity, "idempotency.key_reused");
        problem.GetProperty("status").GetInt32().ShouldBe(422);
        host.State.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task Given_TwoSimultaneousRequestsOnSameKey_When_Sent_Then_ExactlyOneExecutionAndTheOther409InProgress()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("slow", "concurrent");

        var firstTask = host.Client.SendAsync(Post(key, body));
        await host.State.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await host.Client.SendAsync(Post(key, body));
        await ProblemAsync(second, HttpStatusCode.Conflict, "idempotency.in_progress");
        host.State.Release.SetResult();
        var first = await firstTask;

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ManySimultaneousRequestsOnSameKey_When_Sent_Then_ExactlyOneExecution()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("slow", "burst");

        var tasks = Enumerable.Range(0, 10).Select(_ => host.Client.SendAsync(Post(key, body))).ToArray();
        await host.State.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.Delay(300);
        host.State.Release.SetResult();
        var responses = await Task.WhenAll(tasks);

        host.State.Executions.ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(9);
    }

    [Fact]
    public async Task Given_NoIdempotencyKey_When_Sent_Then_400KeyRequired()
    {
        await using var host = await StartAsync();

        var response = await host.Client.SendAsync(Post(null, new OrderRequest("ok", "x")));

        await ProblemAsync(response, HttpStatusCode.BadRequest, "idempotency.key_required");
        host.State.Executions.ShouldBe(0);
    }

    [Theory]
    [InlineData("not-a-uuid")]
    [InlineData("12345")]
    public async Task Given_KeyThatIsNotAUuid_When_Sent_Then_400KeyInvalid(string key)
    {
        await using var host = await StartAsync();

        var response = await host.Client.SendAsync(Post(key, new OrderRequest("ok", "x")));

        await ProblemAsync(response, HttpStatusCode.BadRequest, "idempotency.key_invalid");
        host.State.Executions.ShouldBe(0);
    }

    [Fact]
    public async Task Given_SameKeyFromTwoUsers_When_Sent_Then_BothExecute()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("ok", "shared-key");

        var alice = await host.Client.SendAsync(Post(key, body, user: "alice"));
        var bob = await host.Client.SendAsync(Post(key, body, user: "bob"));

        alice.StatusCode.ShouldBe(HttpStatusCode.Created);
        bob.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_SameKeyAndBody_When_OtherEstablishment_Then_NotReplayed()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("ok", "establishment-scoped");
        var establishmentA = Guid.NewGuid();
        var establishmentB = Guid.NewGuid();

        var inA = await host.Client.SendAsync(Post(key, body, establishmentId: establishmentA));
        var inB = await host.Client.SendAsync(Post(key, body, establishmentId: establishmentB));
        var againInA = await host.Client.SendAsync(Post(key, body, establishmentId: establishmentA));

        inA.StatusCode.ShouldBe(HttpStatusCode.Created);
        inB.StatusCode.ShouldBe(HttpStatusCode.Created);
        inB.Headers.Contains("Idempotency-Replayed").ShouldBeFalse();
        againInA.Headers.GetValues("Idempotency-Replayed").ShouldBe(["true"]);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_SameKeyAndBody_When_OtherQueryString_Then_NotReplayed()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("ok", "query-scoped");

        var first = await host.Client.SendAsync(Post(key, body, route: Route + "?kind=a"));
        var second = await host.Client.SendAsync(Post(key, body, route: Route + "?kind=b"));
        var replay = await host.Client.SendAsync(Post(key, body, route: Route + "?kind=a"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.Headers.Contains("Idempotency-Replayed").ShouldBeFalse();
        replay.Headers.GetValues("Idempotency-Replayed").ShouldBe(["true"]);
        host.State.Executions.ShouldBe(2);
    }

    /// <summary>Magasin qui enregistre les clés réservées avant de déléguer au magasin en mémoire.</summary>
    private sealed class RecordingStore : Healthy.Shared.Infrastructure.Caching.IIdempotencyStore
    {
        private readonly Healthy.Shared.Web.Idempotency.InMemoryIdempotencyStore _inner = new(TimeProvider.System);

        public List<string> Keys { get; } = [];

        public Task<Healthy.Shared.Infrastructure.Caching.IdempotencyReservation> TryReserveAsync(string key, string fingerprint, TimeSpan reservationTtl, CancellationToken cancellationToken = default)
        {
            lock (Keys)
                Keys.Add(key);
            return _inner.TryReserveAsync(key, fingerprint, reservationTtl, cancellationToken);
        }

        public Task CompleteAsync(string key, string token, Healthy.Shared.Infrastructure.Caching.IdempotentResponse response, TimeSpan retention, CancellationToken cancellationToken = default) =>
            _inner.CompleteAsync(key, token, response, retention, cancellationToken);

        public Task ReleaseAsync(string key, string token, CancellationToken cancellationToken = default) => _inner.ReleaseAsync(key, token, cancellationToken);
    }

    [Fact]
    public async Task Given_PathAndQuery_When_ReservingKey_Then_StoreKeyHoldsTheirHashAndNeverTheClearText()
    {
        var store = new RecordingStore();
        await using var host = await StartAsync(configureServices: services => services.AddSingleton<Healthy.Shared.Infrastructure.Caching.IIdempotencyStore>(store));
        var key = NewKey();
        var body = new OrderRequest("ok", "hashed-path");

        await host.Client.SendAsync(Post(key, body, route: Route + "?email=a%40b.ci"));
        await host.Client.SendAsync(Post(key, body, route: Route + "?email=c%40d.ci"));

        store.Keys.Count.ShouldBe(2);
        store.Keys.ShouldAllBe(k => !k.Contains("idempotency-probe") && !k.Contains("a%40b.ci") && !k.Contains("c%40d.ci"));
        store.Keys.Distinct().Count().ShouldBe(2);
        store.Keys[0].ShouldMatch("^idem:alice:none:POST:[0-9a-f]{64}:" + key + "$");
    }

    [Fact]
    public async Task Given_SameKeyBodyAndPath_When_ReservedTwice_Then_StoreKeyIsStable()
    {
        var store = new RecordingStore();
        await using var host = await StartAsync(configureServices: services => services.AddSingleton<Healthy.Shared.Infrastructure.Caching.IIdempotencyStore>(store));
        var key = NewKey();
        var body = new OrderRequest("ok", "stable");

        await host.Client.SendAsync(Post(key, body));
        await host.Client.SendAsync(Post(key, body));

        store.Keys.Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Given_ReservationThatExpired_When_Replayed_Then_ExecutesAgain()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("slow", "expiring");
        var firstTask = host.Client.SendAsync(Post(key, body));
        await host.State.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        host.Time.Advance(TimeSpan.FromSeconds(61));
        var secondTask = host.Client.SendAsync(Post(key, body));
        await Task.Delay(300);
        host.State.Release.SetResult();
        await firstTask;
        var second = await secondTask;

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_StoredResponseOlderThanRetention_When_Replayed_Then_ExecutesAgain()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("ok", "old");
        await host.Client.SendAsync(Post(key, body));

        host.Time.Advance(TimeSpan.FromHours(23));
        await host.Client.SendAsync(Post(key, body));
        host.State.Executions.ShouldBe(1);
        host.Time.Advance(TimeSpan.FromHours(2));
        var third = await host.Client.SendAsync(Post(key, body));

        third.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ServerError_When_RetriedWithSameKey_Then_KeyIsReleasedAndActionRunsAgain()
    {
        await using var host = await StartAsync();
        var key = NewKey();

        var first = await host.Client.SendAsync(Post(key, new OrderRequest("server-error", "x")));
        var second = await host.Client.SendAsync(Post(key, new OrderRequest("server-error", "x")));

        first.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        second.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_UnhandledException_When_RetriedWithSameKey_Then_KeyIsReleasedAndActionRunsAgain()
    {
        await using var host = await StartAsync();
        var key = NewKey();

        var first = await host.Client.SendAsync(Post(key, new OrderRequest("throw", "x")));
        var second = await host.Client.SendAsync(Post(key, new OrderRequest("throw", "x")));

        first.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        second.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        host.State.Executions.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ClientError_When_Replayed_Then_The4xxResponseIsReplayedWithoutExecution()
    {
        await using var host = await StartAsync();
        var key = NewKey();
        var body = new OrderRequest("bad-request", "x");

        var first = await host.Client.SendAsync(Post(key, body));
        var second = await host.Client.SendAsync(Post(key, body));

        first.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        second.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await second.Content.ReadAsStringAsync()).ShouldBe(await first.Content.ReadAsStringAsync());
        host.State.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ActionWithoutIdempotentAttribute_When_SentWithoutKey_Then_Succeeds()
    {
        await using var host = await StartAsync();

        var response = await host.Client.SendAsync(Post(null, new OrderRequest("ok", "x"), route: "/idempotency-probe/not-idempotent"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_ErrorResponse_When_Returned_Then_ItCarriesCorrelationId()
    {
        await using var host = await StartAsync();
        var request = Post(null, new OrderRequest("ok", "x"));
        request.Headers.Add(CorrelationIdConstants.HeaderName, "corr-42");

        var problem = await ProblemAsync(await host.Client.SendAsync(request), HttpStatusCode.BadRequest, "idempotency.key_required");

        problem.GetProperty("correlationId").GetString().ShouldBe("corr-42");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/idempotency.key_required");
    }

    [Fact]
    public async Task Given_ConfiguredRetention_When_Bound_Then_OptionsAreReadAndInMemoryStoreIsUsed()
    {
        await using var host = await StartAsync(new Dictionary<string, string?>
        {
            ["Idempotency:ReservationTtlSeconds"] = "5",
            ["Idempotency:ResponseRetentionHours"] = "1"
        });
        var key = NewKey();
        var body = new OrderRequest("ok", "x");
        await host.Client.SendAsync(Post(key, body));

        host.Time.Advance(TimeSpan.FromMinutes(61));
        await host.Client.SendAsync(Post(key, body));

        host.State.Executions.ShouldBe(2);
        host.App.Services.GetRequiredService<IIdempotencyStore>().ShouldBeOfType<InMemoryIdempotencyStore>();
    }
}

/// <summary>Contrôleur de test : une action idempotente et une qui ne l'est pas.</summary>
[ApiController]
[Route("idempotency-probe")]
public sealed class IdempotencyProbeController : ControllerBase
{
    [HttpPost("orders")]
    [Idempotent]
    public async Task<IActionResult> Create([FromBody] IdempotencyFilterTests.OrderRequest request, [FromServices] IdempotencyFilterTests.ProbeState state)
    {
        var execution = state.NextExecution();
        switch (request.Mode)
        {
            case "slow":
                state.Started.TrySetResult();
                await state.Release.Task;
                break;
            case "server-error":
                return StatusCode(500, new { execution });
            case "bad-request":
                return BadRequest(new { execution });
            case "throw":
                throw new InvalidOperationException("boom");
        }

        return Created($"/idempotency-probe/orders/{execution}", new { execution, request.Label });
    }

    [HttpPost("not-idempotent")]
    public IActionResult NotIdempotent() => Ok();
}
