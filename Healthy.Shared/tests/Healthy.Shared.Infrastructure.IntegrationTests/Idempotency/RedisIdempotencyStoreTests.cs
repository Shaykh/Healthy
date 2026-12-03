using System.Net;
using System.Reflection;
using System.Text;
using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using StackExchange.Redis;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Idempotency;

/// <summary>
/// Task 10 (D8, CT-09-009) : la réservation atomique <c>SET … NX PX</c> sur un vrai Redis, sous concurrence, et le filtre <c>[Idempotent]</c>
/// branché sur ce magasin (une exécution, l'autre requête en 409).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class RedisIdempotencyStoreTests(RedisFixture redis)
{
    private static string NewKey() => $"idem:test:{Guid.NewGuid():N}";

    private RedisIdempotencyStore NewStore() => new(ConnectionMultiplexer.Connect(redis.ConnectionString));

    private static IdempotentResponse Response(string body) =>
        new(201, new Dictionary<string, string> { ["Content-Type"] = "application/json" }, Encoding.UTF8.GetBytes(body));

    [Fact]
    public async Task Given_ManyConcurrentReservations_When_SameKey_Then_ExactlyOneIsReserved()
    {
        var store = NewStore();
        var key = NewKey();

        var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ =>
            Task.Run(() => store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30)))));

        results.Count(r => r.Outcome == IdempotencyOutcome.Reserved).ShouldBe(1);
        results.Count(r => r.Outcome == IdempotencyOutcome.InProgress).ShouldBe(49);
    }

    [Fact]
    public async Task Given_CompletedKey_When_Reserved_Then_StoredResponseIsReplayed()
    {
        var store = NewStore();
        var key = NewKey();
        var first = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));
        await store.CompleteAsync(key, first.Token!, Response("{\"id\":1}"), TimeSpan.FromMinutes(5));

        var replay = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        replay.Outcome.ShouldBe(IdempotencyOutcome.Completed);
        replay.Response!.StatusCode.ShouldBe(201);
        replay.Response.Headers["Content-Type"].ShouldBe("application/json");
        Encoding.UTF8.GetString(replay.Response.Body).ShouldBe("{\"id\":1}");
    }

    [Fact]
    public async Task Given_ExistingKey_When_ReservedWithAnotherFingerprint_Then_FingerprintMismatch()
    {
        var store = NewStore();
        var key = NewKey();
        await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        var other = await store.TryReserveAsync(key, "other", TimeSpan.FromSeconds(30));

        other.Outcome.ShouldBe(IdempotencyOutcome.FingerprintMismatch);
    }

    [Fact]
    public async Task Given_ReleasedKey_When_Reserved_Then_ItIsReservedAgain()
    {
        var store = NewStore();
        var key = NewKey();
        var first = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        await store.ReleaseAsync(key, first.Token!);
        var again = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        again.Outcome.ShouldBe(IdempotencyOutcome.Reserved);
    }

    [Fact]
    public async Task Given_ReleaseWithAnotherToken_When_Released_Then_ReservationIsKept()
    {
        var store = NewStore();
        var key = NewKey();
        await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        await store.ReleaseAsync(key, "not-the-owner");
        var again = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        again.Outcome.ShouldBe(IdempotencyOutcome.InProgress);
    }

    [Fact]
    public async Task Given_ExpiredReservation_When_Reserved_Then_ItIsReservedAgain()
    {
        var store = NewStore();
        var key = NewKey();
        await store.TryReserveAsync(key, "fp", TimeSpan.FromMilliseconds(200));

        await Task.Delay(400);
        var again = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        again.Outcome.ShouldBe(IdempotencyOutcome.Reserved);
    }

    [Fact]
    public async Task Given_CompletionByAStaleOwner_When_Completed_Then_NewOwnerReservationIsNotOverwritten()
    {
        var store = NewStore();
        var key = NewKey();
        var stale = await store.TryReserveAsync(key, "fp", TimeSpan.FromMilliseconds(200));
        await Task.Delay(400);
        var current = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        await store.CompleteAsync(key, stale.Token!, Response("stale"), TimeSpan.FromMinutes(5));
        var probe = await store.TryReserveAsync(key, "fp", TimeSpan.FromSeconds(30));

        current.Outcome.ShouldBe(IdempotencyOutcome.Reserved);
        probe.Outcome.ShouldBe(IdempotencyOutcome.InProgress);
    }

    [Fact]
    public async Task Given_TwoSimultaneousRequestsThroughTheFilter_When_OnRedis_Then_ExactlyOneExecutionAndTheOther409()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Redis:ConnectionString"] = redis.ConnectionString });
        var state = new RedisProbeState();
        builder.Services.AddSingleton(state);
        builder.Services
            .AddControllers(options => options.Filters.Add<ProblemDetailsEnrichmentFilter>())
            .ConfigureApplicationPartManager(manager =>
            {
                manager.ApplicationParts.Clear();
                manager.ApplicationParts.Add(new ProbePart());
            });
        builder.Services.AddIdempotency(builder.Configuration);
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        app.Services.GetRequiredService<IIdempotencyStore>().ShouldBeOfType<RedisIdempotencyStore>();
        var address = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var key = Guid.NewGuid().ToString();

        HttpRequestMessage Post() => new(HttpMethod.Post, "/redis-idempotency-probe")
        {
            Headers = { { "Idempotency-Key", key } },
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };

        var firstTask = client.SendAsync(Post());
        await state.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await client.SendAsync(Post());
        state.Release.SetResult();
        var first = await firstTask;

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        state.Executions.ShouldBe(1);

        var replay = await client.SendAsync(Post());
        replay.StatusCode.ShouldBe(HttpStatusCode.Created);
        state.Executions.ShouldBe(1);
    }

    /// <summary>Compteur d'exécutions et verrous de l'action de test.</summary>
    public sealed class RedisProbeState
    {
        private int _executions;

        public int Executions => _executions;

        public int Next() => Interlocked.Increment(ref _executions);

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class ProbePart : ApplicationPart, IApplicationPartTypeProvider
    {
        public override string Name => nameof(ProbePart);

        public IEnumerable<TypeInfo> Types => [typeof(RedisIdempotencyProbeController).GetTypeInfo()];
    }
}

/// <summary>Contrôleur de test : création idempotente qui attend un verrou pour rendre la concurrence déterministe.</summary>
[ApiController]
[Route("redis-idempotency-probe")]
public sealed class RedisIdempotencyProbeController : ControllerBase
{
    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create([FromServices] RedisIdempotencyStoreTests.RedisProbeState state)
    {
        var execution = state.Next();
        state.Started.TrySetResult();
        await state.Release.Task;
        return Created($"/redis-idempotency-probe/{execution}", new { execution });
    }
}
