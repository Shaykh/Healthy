using System.Linq.Expressions;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class EstablishmentQueryFilterTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();
    private static readonly Guid PatientOne = Guid.NewGuid();

    [Fact]
    public void Given_ScopedEntity_When_BuildingModel_Then_FilterReadsOnlyAConstantTypedAsTheDbContext()
    {
        // Le modèle est mis en cache par type de contexte : la constante est l'instance qui l'a construit (pas forcément celle-ci) ;
        // EF la remplace par le contexte courant à chaque requête (voir les tests fonctionnels ci-dessous).
        using var context = NewContext(new InMemoryRoot(), EstablishmentA, null);

        var filter = FilterOf<EstablishmentItem>(context);

        var constants = Constants(filter);
        constants.ShouldNotBeEmpty();
        constants.ShouldAllBe(c => c.Type == typeof(FilterTestContext) && c.Value is FilterTestContext);
    }

    [Fact]
    public void Given_EstablishmentOnlyEntity_When_BuildingModel_Then_FilterDoesNotReadThePatient()
    {
        using var context = NewContext(new InMemoryRoot(), EstablishmentA, null);

        var text = FilterOf<EstablishmentItem>(context).ToString();

        text.ShouldContain("CurrentEstablishmentId");
        text.ShouldNotContain("CurrentPatientId");
    }

    [Fact]
    public void Given_PatientOnlyEntity_When_BuildingModel_Then_FilterDoesNotReadTheEstablishment()
    {
        using var context = NewContext(new InMemoryRoot(), null, PatientOne);

        var text = FilterOf<PatientItem>(context).ToString();

        text.ShouldContain("CurrentPatientId");
        text.ShouldNotContain("CurrentEstablishmentId");
    }

    [Fact]
    public void Given_EntityWithBothMarkers_When_BuildingModel_Then_OneFilterCombinesBothWithOr()
    {
        using var context = NewContext(new InMemoryRoot(), EstablishmentA, PatientOne);

        var filter = FilterOf<EstablishmentPatientItem>(context);

        filter.Body.NodeType.ShouldBe(ExpressionType.OrElse);
        filter.ToString().ShouldContain("CurrentEstablishmentId");
        filter.ToString().ShouldContain("CurrentPatientId");
    }

    [Fact]
    public void Given_UnmarkedEntity_When_BuildingModel_Then_NoFilter()
    {
        using var context = NewContext(new InMemoryRoot(), EstablishmentA, null);

        context.Model.FindEntityType(typeof(PlainItem))!.GetDeclaredQueryFilters().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoContextsInTheSameProcess_When_QueryingUnderDifferentEstablishments_Then_EachSeesOnlyItsRows()
    {
        var root = new InMemoryRoot();
        await using (var seed = NewContext(root, EstablishmentA, null))
        {
            seed.EstablishmentItems.Add(new EstablishmentItem { Id = 1, EstablishmentId = EstablishmentA, Label = "a" });
            seed.EstablishmentItems.Add(new EstablishmentItem { Id = 2, EstablishmentId = EstablishmentB, Label = "b" });
            await seed.SaveChangesAsync();
        }

        await using var contextA = NewContext(root, EstablishmentA, null);
        await using var contextB = NewContext(root, EstablishmentB, null);
        await using var contextNone = NewContext(root, null, null);

        (await contextA.EstablishmentItems.Select(i => i.Label).ToListAsync()).ShouldBe(["a"]);
        (await contextB.EstablishmentItems.Select(i => i.Label).ToListAsync()).ShouldBe(["b"]);
        (await contextNone.EstablishmentItems.ToListAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PatientScope_When_Querying_Then_RowsOfThePatientAreVisibleAcrossEstablishments()
    {
        var root = new InMemoryRoot();
        var otherPatient = Guid.NewGuid();
        await using (var seed = NewContext(root, null, null))
        {
            seed.EstablishmentPatientItems.AddRange(
                new EstablishmentPatientItem { Id = 1, EstablishmentId = EstablishmentA, PatientId = PatientOne, Label = "own-a" },
                new EstablishmentPatientItem { Id = 2, EstablishmentId = EstablishmentB, PatientId = PatientOne, Label = "own-b" },
                new EstablishmentPatientItem { Id = 3, EstablishmentId = EstablishmentB, PatientId = otherPatient, Label = "other" });
            await seed.SaveChangesAsync();
        }

        await using var patientContext = NewContext(root, null, PatientOne);
        await using var staffContext = NewContext(root, EstablishmentB, null);

        (await patientContext.EstablishmentPatientItems.Select(i => i.Label).OrderBy(l => l).ToListAsync()).ShouldBe(["own-a", "own-b"]);
        (await staffContext.EstablishmentPatientItems.Select(i => i.Label).OrderBy(l => l).ToListAsync()).ShouldBe(["other", "own-b"]);
    }

    [Fact]
    public async Task Given_ContextBuiltFirstUnderAnEstablishment_When_AnotherContextQueries_Then_FilterIsNotFrozenOnTheFirstValues()
    {
        var root = new InMemoryRoot();
        await using (var first = NewContext(root, EstablishmentA, null))
            _ = first.Model;

        await using (var seed = NewContext(root, EstablishmentB, null))
        {
            seed.EstablishmentItems.Add(new EstablishmentItem { Id = 9, EstablishmentId = EstablishmentB, Label = "b-only" });
            await seed.SaveChangesAsync();
        }

        await using var second = NewContext(root, EstablishmentB, null);

        (await second.EstablishmentItems.Select(i => i.Label).ToListAsync()).ShouldBe(["b-only"]);
    }

    private static LambdaExpression FilterOf<TEntity>(DbContext context) =>
        context.Model.FindEntityType(typeof(TEntity))!.GetDeclaredQueryFilters().Single().Expression!;

    private static List<ConstantExpression> Constants(Expression expression)
    {
        var visitor = new ConstantCollector();
        visitor.Visit(expression);
        return visitor.Found;
    }

    private static FilterTestContext NewContext(InMemoryRoot root, Guid? establishmentId, Guid? patientId) =>
        new(new DbContextOptionsBuilder<FilterTestContext>().UseInMemoryDatabase("filters", root.Root).Options, establishmentId, patientId);

    private sealed class InMemoryRoot
    {
        public Microsoft.EntityFrameworkCore.Storage.InMemoryDatabaseRoot Root { get; } = new();
    }

    private sealed class ConstantCollector : ExpressionVisitor
    {
        public List<ConstantExpression> Found { get; } = [];

        protected override Expression VisitConstant(ConstantExpression node)
        {
            Found.Add(node);
            return base.VisitConstant(node);
        }
    }

    private sealed class EstablishmentItem : IEstablishmentScoped
    {
        public int Id { get; set; }

        public Guid EstablishmentId { get; set; }

        public string Label { get; set; } = string.Empty;
    }

    private sealed class PatientItem : IPatientScoped
    {
        public int Id { get; set; }

        public Guid PatientId { get; set; }
    }

    private sealed class EstablishmentPatientItem : IEstablishmentScoped, IPatientScoped
    {
        public int Id { get; set; }

        public Guid EstablishmentId { get; set; }

        public Guid PatientId { get; set; }

        public string Label { get; set; } = string.Empty;
    }

    private sealed class PlainItem
    {
        public int Id { get; set; }
    }

    private sealed class FilterTestContext(DbContextOptions<FilterTestContext> options, Guid? establishmentId, Guid? patientId)
        : DbContext(options), IEstablishmentFilterSource
    {
        public Guid? CurrentEstablishmentId { get; } = establishmentId;

        public Guid? CurrentPatientId { get; } = patientId;

        public DbSet<EstablishmentItem> EstablishmentItems => Set<EstablishmentItem>();

        public DbSet<PatientItem> PatientItems => Set<PatientItem>();

        public DbSet<EstablishmentPatientItem> EstablishmentPatientItems => Set<EstablishmentPatientItem>();

        public DbSet<PlainItem> PlainItems => Set<PlainItem>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EstablishmentItem>();
            modelBuilder.Entity<PatientItem>();
            modelBuilder.Entity<EstablishmentPatientItem>();
            modelBuilder.Entity<PlainItem>();
            modelBuilder.ApplyEstablishmentQueryFilters(this);
        }
    }
}
