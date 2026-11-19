using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Outbox;

/// <summary>
/// Propriété du bail (REV-01-001) : une instance qui a perdu son bail ne doit ni effacer celui d'une autre instance,
/// ni comptabiliser un échec sur une ligne qui ne lui appartient plus ou qui est déjà traitée.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class OutboxStoreLeaseOwnershipTests(PostgreSqlFixture postgres)
{
    private const string InstanceA = "instance-a";
    private const string InstanceB = "instance-b";

    private static async Task<OutboxMessage> LoadAsync(string connectionString, Guid id)
    {
        await using var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        return await context.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id);
    }

    private async Task<(string ConnectionString, Guid Id)> SeedAsync(string databaseName)
    {
        var connectionString = await postgres.CreateDatabaseAsync(databaseName);
        await OutboxTestData.EnsureSchemaAsync(connectionString);
        var id = (await OutboxTestData.SeedAsync(connectionString, MessagingTestNames.Create(), 1)).Single();
        return (connectionString, id);
    }

    /// <summary>A réserve la ligne, le bail expire, B la réserve : l'échec tardif de A n'a aucun effet sur la ligne de B.</summary>
    [Fact]
    public async Task Given_LeaseTakenOverByAnotherInstance_When_FormerOwnerMarksFailed_Then_RowIsUnchanged()
    {
        var (connectionString, id) = await SeedAsync("outbox_ownership_failed");
        await using var contextA = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        await using var contextB = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var storeA = new EfCoreOutboxStore(contextA);
        var storeB = new EfCoreOutboxStore(contextB);

        (await storeA.ClaimPendingAsync(10, null, InstanceA, TimeSpan.FromMilliseconds(200))).Count.ShouldBe(1);
        await Task.Delay(TimeSpan.FromMilliseconds(500)); // le bail de A expire
        (await storeB.ClaimPendingAsync(10, null, InstanceB, TimeSpan.FromMinutes(5))).Count.ShouldBe(1);
        var beforeFailure = await LoadAsync(connectionString, id);

        await storeA.MarkFailedAsync(id, InstanceA, "late failure of the former owner");

        var after = await LoadAsync(connectionString, id);
        after.LockedBy.ShouldBe(InstanceB);
        after.LockedUntilUtc.ShouldBe(beforeFailure.LockedUntilUtc, "the lease of another instance must not be cleared");
        after.AttemptCount.ShouldBe(0);
        after.Error.ShouldBeNull();
    }

    /// <summary>Le propriétaire du bail qui échoue comptabilise l'échec et libère le bail (comportement nominal, témoin du test précédent).</summary>
    [Fact]
    public async Task Given_LeaseOwner_When_MarkingFailed_Then_AttemptIsCountedAndLeaseReleased()
    {
        var (connectionString, id) = await SeedAsync("outbox_ownership_owner");
        await using var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var store = new EfCoreOutboxStore(context);
        (await store.ClaimPendingAsync(10, null, InstanceA, TimeSpan.FromMinutes(5))).Count.ShouldBe(1);

        await store.MarkFailedAsync(id, InstanceA, "publication failed");

        var after = await LoadAsync(connectionString, id);
        after.AttemptCount.ShouldBe(1);
        after.Error.ShouldBe("publication failed");
        after.LockedUntilUtc.ShouldBeNull();
        after.ProcessedAtUtc.ShouldBeNull();
    }

    /// <summary>Une ligne déjà traitée ne reçoit ni erreur ni tentative supplémentaire.</summary>
    [Fact]
    public async Task Given_ProcessedRow_When_MarkingFailed_Then_RowIsUnchanged()
    {
        var (connectionString, id) = await SeedAsync("outbox_ownership_processed");
        await using var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var store = new EfCoreOutboxStore(context);
        (await store.ClaimPendingAsync(10, null, InstanceA, TimeSpan.FromMinutes(5))).Count.ShouldBe(1);
        await store.MarkProcessedAsync(id, InstanceA);

        await store.MarkFailedAsync(id, InstanceA, "failure reported after the row was processed");

        var after = await LoadAsync(connectionString, id);
        after.ProcessedAtUtc.ShouldNotBeNull();
        after.AttemptCount.ShouldBe(0);
        after.Error.ShouldBeNull();
    }

    /// <summary>La ligne est marquée traitée même par une instance qui n'est plus propriétaire, sans libérer le bail d'une autre.</summary>
    [Fact]
    public async Task Given_LeaseTakenOverByAnotherInstance_When_FormerOwnerMarksProcessed_Then_RowIsProcessedAndOtherLeaseKept()
    {
        var (connectionString, id) = await SeedAsync("outbox_ownership_processed_other");
        await using var contextA = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        await using var contextB = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var storeA = new EfCoreOutboxStore(contextA);
        var storeB = new EfCoreOutboxStore(contextB);

        (await storeA.ClaimPendingAsync(10, null, InstanceA, TimeSpan.FromMilliseconds(200))).Count.ShouldBe(1);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        (await storeB.ClaimPendingAsync(10, null, InstanceB, TimeSpan.FromMinutes(5))).Count.ShouldBe(1);
        var beforeProcessed = await LoadAsync(connectionString, id);

        await storeA.MarkProcessedAsync(id, InstanceA);

        var after = await LoadAsync(connectionString, id);
        after.ProcessedAtUtc.ShouldNotBeNull("the publication did happen: the row must be marked processed");
        after.LockedBy.ShouldBe(InstanceB);
        after.LockedUntilUtc.ShouldBe(beforeProcessed.LockedUntilUtc, "the lease of another instance must not be cleared");
    }

    /// <summary>Le propriétaire qui marque la ligne traitée libère son bail.</summary>
    [Fact]
    public async Task Given_LeaseOwner_When_MarkingProcessed_Then_LeaseIsReleased()
    {
        var (connectionString, id) = await SeedAsync("outbox_ownership_processed_owner");
        await using var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var store = new EfCoreOutboxStore(context);
        (await store.ClaimPendingAsync(10, null, InstanceA, TimeSpan.FromMinutes(5))).Count.ShouldBe(1);

        await store.MarkProcessedAsync(id, InstanceA);

        var after = await LoadAsync(connectionString, id);
        after.ProcessedAtUtc.ShouldNotBeNull();
        after.LockedUntilUtc.ShouldBeNull();
        after.Error.ShouldBeNull();
    }
}
