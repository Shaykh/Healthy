using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class EstablishmentRlsMigrationExtensionsTests
{
    private const string EstablishmentPredicate = "\"establishment_id\" = NULLIF(current_setting('app.establishment_id', true), '')::uuid";
    private const string PatientPredicate = "\"patient_id\" = NULLIF(current_setting('app.patient_id', true), '')::uuid";

    [Fact]
    public void Given_Table_When_BuildingSql_Then_EnablesAndForcesRowLevelSecurity()
    {
        var sql = EstablishmentRlsMigrationExtensions.BuildSql("isolation_items");

        sql.ShouldContain("ALTER TABLE \"isolation_items\" ENABLE ROW LEVEL SECURITY;");
        sql.ShouldContain("ALTER TABLE \"isolation_items\" FORCE ROW LEVEL SECURITY;");
        sql.ShouldContain("CREATE POLICY establishment_isolation ON \"isolation_items\"");
    }

    [Fact]
    public void Given_NoPatientColumn_When_BuildingSql_Then_PredicateUsesNullifOnEstablishmentOnly()
    {
        var sql = EstablishmentRlsMigrationExtensions.BuildSql("isolation_items");

        sql.ShouldContain(EstablishmentPredicate);
        sql.ShouldNotContain("app.patient_id");
        sql.ShouldNotContain(" OR ");
    }

    [Fact]
    public void Given_PatientColumn_When_BuildingSql_Then_PredicateAddsPatientBranchWithNullif()
    {
        var sql = EstablishmentRlsMigrationExtensions.BuildSql("isolation_items", patientColumn: "patient_id");

        sql.ShouldContain(EstablishmentPredicate);
        sql.ShouldContain("OR " + PatientPredicate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("patient_id")]
    public void Given_Table_When_BuildingSql_Then_UsingAndWithCheckAreIdentical(string? patientColumn)
    {
        var sql = EstablishmentRlsMigrationExtensions.BuildSql("isolation_items", patientColumn);

        var usingStart = sql.IndexOf("USING (", StringComparison.Ordinal);
        var checkStart = sql.IndexOf("WITH CHECK (", StringComparison.Ordinal);
        usingStart.ShouldBeGreaterThan(-1);
        checkStart.ShouldBeGreaterThan(usingStart);

        var usingClause = sql[usingStart..checkStart].Replace("USING", string.Empty);
        var checkClause = sql[checkStart..].Replace("WITH CHECK", string.Empty).TrimEnd(';', ' ', '\n', '\r');
        Normalize(usingClause).ShouldBe(Normalize(checkClause));
    }

    [Fact]
    public void Given_Schema_When_BuildingSql_Then_TableIsQualified()
    {
        var sql = EstablishmentRlsMigrationExtensions.BuildSql("isolation_items", schema: "app");

        sql.ShouldContain("ALTER TABLE \"app\".\"isolation_items\" ENABLE ROW LEVEL SECURITY;");
    }

    [Theory]
    [InlineData("items; DROP TABLE x")]
    [InlineData("it\"ems")]
    [InlineData("")]
    [InlineData("1items")]
    public void Given_InvalidTableName_When_BuildingSql_Then_Throws(string table)
    {
        Should.Throw<ArgumentException>(() => EstablishmentRlsMigrationExtensions.BuildSql(table));
    }

    [Fact]
    public void Given_InvalidColumnName_When_BuildingSql_Then_Throws()
    {
        Should.Throw<ArgumentException>(() => EstablishmentRlsMigrationExtensions.BuildSql("items", patientColumn: "x'; --"));
    }

    [Fact]
    public void Given_MigrationBuilder_When_EnablingRls_Then_AddsASqlOperationWithThePolicy()
    {
        var builder = new MigrationBuilder(activeProvider: "Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.EnableEstablishmentRls("isolation_items", patientColumn: "patient_id");

        var operation = builder.Operations.ShouldHaveSingleItem().ShouldBeOfType<SqlOperation>();
        operation.Sql.ShouldContain("FORCE ROW LEVEL SECURITY");
        operation.Sql.ShouldContain("WITH CHECK");
        operation.Sql.ShouldContain("NULLIF");
    }

    private static string Normalize(string clause) => string.Concat(clause.Where(c => !char.IsWhiteSpace(c)));
}
