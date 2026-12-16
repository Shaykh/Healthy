using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Guardianships;

/// <summary>Contexte minimal qui porte la projection <c>guardianships</c> (D5).</summary>
public sealed class GuardianshipTestDbContext(DbContextOptions<GuardianshipTestDbContext> options) : DbContext(options), IGuardianshipsDbContext
{
    public DbSet<GuardianshipEntry> Guardianships { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ConfigureGuardianships();
}

/// <summary>
/// Projection générique <c>guardianships</c> contre un vrai PostgreSQL (D5, itération 13) : application idempotente, insensible à l'ordre des événements
/// (pierre tombale du retrait), lecture par <see cref="EfGuardianshipReader{TContext}"/> (représentant légal ou aidant).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class GuardianshipProjectionTests(PostgreSqlFixture postgres)
{
    private static readonly DateTime T0 = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);
    private readonly Guid _dependent = Guid.NewGuid();
    private readonly Guid _guardian = Guid.NewGuid();

    private async Task<DbContextOptions<GuardianshipTestDbContext>> CreateAsync()
    {
        var connection = await postgres.CreateDatabaseAsync("guardianships");
        var options = new DbContextOptionsBuilder<GuardianshipTestDbContext>().UseNpgsql(connection).Options;
        await using var setup = new GuardianshipTestDbContext(options);
        await setup.Database.EnsureCreatedAsync();
        return options;
    }

    private DependentAddedIntegrationEvent Added(DateTime at, bool legal = true) => new()
    {
        DependentPatientId = _dependent,
        GuardianPatientId = _guardian,
        Relationship = "parent",
        LegalRepresentative = legal,
        GuardianKind = legal ? GuardianshipEntry.LegalRepresentative : GuardianshipEntry.Caregiver,
        OccurredOn = at
    };

    private DependentRemovedIntegrationEvent Removed(DateTime at) =>
        new() { DependentPatientId = _dependent, GuardianPatientId = _guardian, RemovedAt = at, OccurredOn = at };

    private DependentUpdatedIntegrationEvent Updated(DateTime at, string kind) => new()
    {
        DependentPatientId = _dependent,
        GuardianPatientId = _guardian,
        Relationship = "tuteur",
        GuardianKind = kind,
        ChangedFields = ["relationship"],
        OccurredOn = at
    };

    private static async Task ApplyAsync(DbContextOptions<GuardianshipTestDbContext> options, Func<GuardianshipProjection<GuardianshipTestDbContext>, Task> action)
    {
        await using var db = new GuardianshipTestDbContext(options);
        await action(new GuardianshipProjection<GuardianshipTestDbContext>(db));
    }

    private async Task<(bool Guardian, bool Legal)> ReadAsync(DbContextOptions<GuardianshipTestDbContext> options)
    {
        await using var db = new GuardianshipTestDbContext(options);
        var reader = new EfGuardianshipReader<GuardianshipTestDbContext>(db);
        return (await reader.IsGuardianAsync(_guardian, _dependent), await reader.IsLegalRepresentativeAsync(_guardian, _dependent));
    }

    [Fact]
    public async Task Given_LegalRepresentativeAdded_When_Reading_Then_GuardianAndLegalRepresentative()
    {
        var options = await CreateAsync();

        await ApplyAsync(options, p => p.ApplyAsync(Added(T0)));

        (await ReadAsync(options)).ShouldBe((true, true));
    }

    [Fact]
    public async Task Given_CaregiverAdded_When_Reading_Then_GuardianButNotLegalRepresentative()
    {
        var options = await CreateAsync();

        await ApplyAsync(options, p => p.ApplyAsync(Added(T0, legal: false)));

        (await ReadAsync(options)).ShouldBe((true, false));
    }

    [Fact]
    public async Task Given_SameEventsDeliveredTwice_When_Applied_Then_StateIsUnchangedAndSingleRow()
    {
        var options = await CreateAsync();

        for (var i = 0; i < 2; i++)
        {
            await ApplyAsync(options, p => p.ApplyAsync(Added(T0)));
            await ApplyAsync(options, p => p.ApplyAsync(Removed(T0.AddMinutes(5))));
        }

        (await ReadAsync(options)).ShouldBe((false, false));
        await using var db = new GuardianshipTestDbContext(options);
        (await db.Guardianships.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Given_RemovedDeliveredBeforeAdded_When_Applied_Then_RemovalWins()
    {
        var options = await CreateAsync();

        await ApplyAsync(options, p => p.ApplyAsync(Removed(T0.AddMinutes(5))));
        await ApplyAsync(options, p => p.ApplyAsync(Added(T0)));

        (await ReadAsync(options)).ShouldBe((false, false));
    }

    [Fact]
    public async Task Given_ReAddedAfterRemoval_When_Applied_Then_GuardianAgain()
    {
        var options = await CreateAsync();

        await ApplyAsync(options, p => p.ApplyAsync(Added(T0)));
        await ApplyAsync(options, p => p.ApplyAsync(Removed(T0.AddMinutes(5))));
        await ApplyAsync(options, p => p.ApplyAsync(Added(T0.AddMinutes(10), legal: false)));

        (await ReadAsync(options)).ShouldBe((true, false));
    }

    [Fact]
    public async Task Given_UpdateDeliveredBeforeAdd_When_Applied_Then_UpdateKindIsKept()
    {
        var options = await CreateAsync();

        await ApplyAsync(options, p => p.ApplyAsync(Updated(T0.AddMinutes(5), GuardianshipEntry.Caregiver)));
        await ApplyAsync(options, p => p.ApplyAsync(Added(T0, legal: true)));

        (await ReadAsync(options)).ShouldBe((true, false));
        await using var db = new GuardianshipTestDbContext(options);
        (await db.Guardianships.SingleAsync()).Relationship.ShouldBe("tuteur");
    }

    [Fact]
    public async Task Given_AnyOrderOfEvents_When_Applied_Then_FinalStateIsTheSame()
    {
        var events = new Func<GuardianshipProjection<GuardianshipTestDbContext>, Task>[]
        {
            p => p.ApplyAsync(Added(T0)),
            p => p.ApplyAsync(Updated(T0.AddMinutes(2), GuardianshipEntry.Caregiver)),
            p => p.ApplyAsync(Removed(T0.AddMinutes(4))),
            p => p.ApplyAsync(new DependentGuardianAddedIntegrationEvent
            {
                DependentPatientId = _dependent, GuardianPatientId = _guardian, AddedByPatientId = Guid.NewGuid(),
                GuardianKind = GuardianshipEntry.LegalRepresentative, OccurredOn = T0.AddMinutes(6)
            })
        };
        var orders = new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 1, 0 }, new[] { 2, 0, 3, 1 }, new[] { 1, 3, 0, 2 } };

        foreach (var order in orders)
        {
            var options = await CreateAsync();
            foreach (var index in order)
                await ApplyAsync(options, events[index]);

            // Dernier événement dans le temps : l'ajout du responsable (représentant légal), après le retrait.
            (await ReadAsync(options)).ShouldBe((true, true), string.Join(",", order));
        }
    }
}
