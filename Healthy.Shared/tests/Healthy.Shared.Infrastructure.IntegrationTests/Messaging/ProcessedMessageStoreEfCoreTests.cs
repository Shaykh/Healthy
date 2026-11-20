using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// Test 5.B.7 (itération 02, D4) : le magasin d'idempotence durable contre un vrai PostgreSQL. Le claim est atomique
/// (<c>INSERT … ON CONFLICT … DO UPDATE … WHERE "ExpiresAtUtc" &lt; now()</c>), un claim expiré est réclamable, <c>MarkProcessedAsync</c>
/// prolonge l'expiration à la durée « traité » et la purge supprime les lignes expirées.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ProcessedMessageStoreEfCoreTests(PostgreSqlFixture postgres)
{
    private sealed record Harness(ServiceProvider Provider, ProcessedMessageStoreEfCore Store, DbContextOptions<TestMessagingDbContext> DbOptions) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Provider.DisposeAsync();

        public TestMessagingDbContext NewContext() => new(DbOptions);
    }

    private async Task<Harness> CreateAsync(ProcessedMessageOptions? options = null)
    {
        var connectionString = await postgres.CreateDatabaseAsync("processed_store");
        var dbOptions = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString).Options;
        await using (var setup = new TestMessagingDbContext(dbOptions))
            await setup.Database.EnsureCreatedAsync();

        var services = new ServiceCollection();
        services.AddDbContext<TestMessagingDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<TestMessagingDbContext>());
        var provider = services.BuildServiceProvider();
        var store = new ProcessedMessageStoreEfCore(provider, Options.Create(options ?? new ProcessedMessageOptions()));
        return new Harness(provider, store, dbOptions);
    }

    [Fact]
    public async Task Given_TenConcurrentClaims_When_TryClaim_Then_ExactlyOneSucceeds()
    {
        await using var harness = await CreateAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() => harness.Store.TryClaimAsync("msg-concurrent"))));

        results.Count(claimed => claimed).ShouldBe(1);
        await using var db = harness.NewContext();
        (await db.ProcessedIntegrationMessages.CountAsync(m => m.MessageId == "msg-concurrent")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ActiveClaim_When_TryClaimAgain_Then_ReturnsFalse()
    {
        await using var harness = await CreateAsync();

        (await harness.Store.TryClaimAsync("msg-1")).ShouldBeTrue();

        (await harness.Store.TryClaimAsync("msg-1")).ShouldBeFalse();
        (await harness.Store.HasBeenProcessedAsync("msg-1")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ExpiredClaim_When_TryClaim_Then_ClaimIsTakenOverOnce()
    {
        await using var harness = await CreateAsync();
        (await harness.Store.TryClaimAsync("msg-expired", TimeSpan.FromSeconds(1))).ShouldBeTrue();
        await Task.Delay(TimeSpan.FromSeconds(1.5));

        (await harness.Store.HasBeenProcessedAsync("msg-expired")).ShouldBeFalse("an expired entry is not a processed message");
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => harness.Store.TryClaimAsync("msg-expired"))));

        results.Count(claimed => claimed).ShouldBe(1, "an expired claim can be taken over by exactly one consumer");
        (await harness.Store.TryClaimAsync("msg-expired")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ClaimedMessage_When_MarkProcessed_Then_ExpirationIsExtendedToProcessedDuration()
    {
        await using var harness = await CreateAsync();
        (await harness.Store.TryClaimAsync("msg-mark")).ShouldBeTrue();
        await using (var before = harness.NewContext())
        {
            var claim = await before.ProcessedIntegrationMessages.AsNoTracking().SingleAsync(m => m.MessageId == "msg-mark");
            (claim.ExpiresAtUtc - DateTime.UtcNow).ShouldBeLessThan(TimeSpan.FromMinutes(6), "a claim in progress lasts 5 minutes");
        }

        await harness.Store.MarkProcessedAsync("msg-mark");

        await using var db = harness.NewContext();
        var row = await db.ProcessedIntegrationMessages.AsNoTracking().SingleAsync(m => m.MessageId == "msg-mark");
        (row.ExpiresAtUtc - DateTime.UtcNow).ShouldBeGreaterThan(TimeSpan.FromDays(6.9), "a processed message is kept 7 days");
        (row.ExpiresAtUtc - DateTime.UtcNow).ShouldBeLessThanOrEqualTo(TimeSpan.FromDays(7));
        (await harness.Store.TryClaimAsync("msg-mark")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoClaim_When_MarkProcessed_Then_RowIsCreated()
    {
        await using var harness = await CreateAsync();

        await harness.Store.MarkProcessedAsync("msg-without-claim");

        (await harness.Store.HasBeenProcessedAsync("msg-without-claim")).ShouldBeTrue();
        (await harness.Store.TryClaimAsync("msg-without-claim")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ClaimedMessage_When_RemoveClaim_Then_MessageCanBeClaimedAgain()
    {
        await using var harness = await CreateAsync();
        (await harness.Store.TryClaimAsync("msg-remove")).ShouldBeTrue();

        await harness.Store.RemoveClaimAsync("msg-remove");

        (await harness.Store.HasBeenProcessedAsync("msg-remove")).ShouldBeFalse();
        (await harness.Store.TryClaimAsync("msg-remove")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ConfiguredDurations_When_ClaimAndMark_Then_TheyAreUsed()
    {
        await using var harness = await CreateAsync(new ProcessedMessageOptions { ClaimTtlMinutes = 1, ProcessedTtlDays = 1 });

        await harness.Store.TryClaimAsync("msg-options");
        await using (var claimDb = harness.NewContext())
        {
            var claim = await claimDb.ProcessedIntegrationMessages.AsNoTracking().SingleAsync(m => m.MessageId == "msg-options");
            (claim.ExpiresAtUtc - DateTime.UtcNow).ShouldBeLessThanOrEqualTo(TimeSpan.FromMinutes(1));
        }

        await harness.Store.MarkProcessedAsync("msg-options");
        await using var db = harness.NewContext();
        var row = await db.ProcessedIntegrationMessages.AsNoTracking().SingleAsync(m => m.MessageId == "msg-options");
        (row.ExpiresAtUtc - DateTime.UtcNow).ShouldBeLessThanOrEqualTo(TimeSpan.FromDays(1));
        (row.ExpiresAtUtc - DateTime.UtcNow).ShouldBeGreaterThan(TimeSpan.FromHours(23));
    }

    [Fact]
    public async Task Given_ExpiredAndActiveRows_When_Purging_Then_OnlyExpiredRowsAreDeleted()
    {
        await using var harness = await CreateAsync();
        await harness.Store.TryClaimAsync("msg-old", TimeSpan.FromSeconds(1));
        await harness.Store.MarkProcessedAsync("msg-recent");
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        var purge = new ProcessedMessagePurgeHostedService(
            harness.Provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ProcessedMessageOptions()),
            NullLogger<ProcessedMessagePurgeHostedService>.Instance);

        var deleted = await purge.PurgeExpiredAsync();

        deleted.ShouldBe(1);
        await using var db = harness.NewContext();
        (await db.ProcessedIntegrationMessages.AnyAsync(m => m.MessageId == "msg-old")).ShouldBeFalse();
        (await db.ProcessedIntegrationMessages.AnyAsync(m => m.MessageId == "msg-recent")).ShouldBeTrue();
    }
}
