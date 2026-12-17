using System.Text.Json;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Migrations;
using Healthy.Staff.Infrastructure.Persistence;
using Healthy.Staff.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Moq;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Persistence;

/// <summary>Modèle EF et migration de l'itération 12, sans base : isolation par établissement, tables transverses, RLS et référentiels initiaux.</summary>
public sealed class ModelAndMigrationTests
{
    private static StaffDbContext NewContext(Guid? establishmentId = null)
    {
        var options = new DbContextOptionsBuilder<StaffDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options;
        var accessor = new Mock<IEstablishmentContext>();
        accessor.SetupGet(c => c.EstablishmentId).Returns(establishmentId);
        return new StaffDbContext(options, accessor.Object);
    }

    private static IEnumerable<string> Statements() =>
        new AddProfessionalsMembershipsActs().UpOperations.OfType<SqlOperation>().Select(op => op.Sql);

    [Fact]
    public void Given_GenderMigration_When_ReadingUp_Then_ExistingValuesAreNormalisedBeforeTheClosedListConstraint()
    {
        var operations = new ProfessionalGenderClosedList().UpOperations;

        var sql = operations.OfType<SqlOperation>().Single().Sql;
        sql.ShouldContain("lower(btrim(\"Gender\"))");
        sql.ShouldContain("ELSE NULL");
        operations.ToList().IndexOf(operations.OfType<SqlOperation>().Single())
            .ShouldBeLessThan(operations.ToList().IndexOf(operations.OfType<AddCheckConstraintOperation>().Single()));
        operations.OfType<AddCheckConstraintOperation>().Single().Sql.ShouldBe("\"Gender\" IN ('female', 'male')");
    }

    [Fact]
    public void Given_Model_When_CheckingScopedEntities_Then_OnlyMembershipsAndActsAreFiltered()
    {
        using var context = NewContext();

        var scoped = context.Model.GetEntityTypes().Where(type => typeof(IEstablishmentScoped).IsAssignableFrom(type.ClrType)).ToList();

        scoped.Select(type => type.ClrType.Name).ShouldBe(["Act", "Membership"], ignoreOrder: true);
        scoped.ShouldAllBe(type => type.GetDeclaredQueryFilters().Count > 0);
    }

    [Fact]
    public void Given_Model_When_CheckingTransverseTables_Then_TheyHaveNoFilter()
    {
        using var context = NewContext();

        foreach (var type in new[] { typeof(Professional), typeof(MembershipLink), typeof(ProfessionalDocument), typeof(ReferentialProjection) })
            context.Model.FindEntityType(type)!.GetDeclaredQueryFilters().ShouldBeEmpty(type.Name);
    }

    [Fact]
    public void Given_ContextSwitchedAfterConstruction_When_ReadingTheFilterSource_Then_TheLiveValueIsUsed()
    {
        var accessor = new Mock<IEstablishmentContext>();
        var options = new DbContextOptionsBuilder<StaffDbContext>().UseNpgsql("Host=localhost;Database=x;Username=x;Password=x").Options;
        using var context = new StaffDbContext(options, accessor.Object);
        var id = Guid.NewGuid();

        context.CurrentEstablishmentId.ShouldBeNull();
        accessor.SetupGet(c => c.EstablishmentId).Returns(id);

        context.CurrentEstablishmentId.ShouldBe(id);
    }

    [Fact]
    public void Given_Model_When_CheckingTheLink_Then_ItHoldsIdentifiersRolesAndStatusOnly()
    {
        using var context = NewContext();

        var columns = context.Model.FindEntityType(typeof(MembershipLink))!.GetProperties().Select(p => p.Name).ToList();

        columns.ShouldNotContain("Email");
        columns.ShouldNotContain("FirstName");
        columns.ShouldNotContain("LastName");
        columns.ShouldNotContain("EstablishmentId");
        columns.ShouldContain("LinkedEstablishmentId");
    }

    [Theory]
    [InlineData("Memberships")]
    [InlineData("Acts")]
    public void Given_Migration_When_ReadingTheRlsStatements_Then_EachMultiEstablishmentTableHasForcedRlsAndAPolicy(string table)
    {
        var sql = string.Join("\n", Statements());

        sql.ShouldContain($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY");
        sql.ShouldContain($"ALTER TABLE \"{table}\" FORCE ROW LEVEL SECURITY");
        sql.ShouldContain($"CREATE POLICY establishment_isolation ON \"{table}\"");
        sql.ShouldContain("\"EstablishmentId\" = NULLIF(current_setting('app.establishment_id', true), '')::uuid");
    }

    [Fact]
    public void Given_Migration_When_ReadingTheRlsStatements_Then_TransverseTablesAreNotProtected()
    {
        var sql = string.Join("\n", Statements());

        foreach (var table in new[] { "Professionals", "MembershipLinks", "ProfessionalDocuments", "ReferentialProjections" })
            sql.ShouldNotContain($"ON \"{table}\"");
    }

    [Fact]
    public void Given_Seed_When_Read_Then_ItHolds10Professions22SpecialtiesAndTheOrderFlags()
    {
        ReferentialSeed.Professions.Count.ShouldBe(10);
        ReferentialSeed.Specialties.Count.ShouldBe(22);
        ReferentialSeed.Professions.Where(p => p.RequiresOrderRegistration).Select(p => p.Code)
            .ShouldBe(["medecin", "chirurgien-dentiste", "pharmacien", "sage-femme"], ignoreOrder: true);
        ReferentialSeed.Professions.Select(p => p.Code).ShouldNotContain("communes");
    }

    // Garde-fou contre la dérive (D15) : la projection initiale de Staff reprend exactement les codes et le drapeau « Ordre exigé » du seed de Directory.
    [Fact]
    public void Given_DirectorySeedFile_When_ComparedToTheStaffSeed_Then_CodesAndOrderFlagsAreIdentical()
    {
        var entries = ReadDirectorySeed();

        var professions = entries.Where(e => e.Kind == "professions").Select(e => (e.Code, e.RequiresOrderRegistration ?? false)).ToList();
        var specialties = entries.Where(e => e.Kind == "specialties").Select(e => e.Code).ToList();

        ReferentialSeed.Professions.Select(p => (p.Code, p.RequiresOrderRegistration)).ShouldBe(professions);
        ReferentialSeed.Specialties.ShouldBe(specialties);
    }

    private static List<DirectorySeedEntry> ReadDirectorySeed()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Directory", "src", "Healthy.Directory.Infrastructure", "Seed", "referentials.json")))
            directory = directory.Parent;

        directory.ShouldNotBeNull("The repository root holding Healthy.Directory must be found from the test output directory.");
        var path = Path.Combine(directory.FullName, "Healthy.Directory", "src", "Healthy.Directory.Infrastructure", "Seed", "referentials.json");
        return JsonSerializer.Deserialize<List<DirectorySeedEntry>>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private sealed record DirectorySeedEntry(string Kind, string Code, bool? RequiresOrderRegistration);
}
