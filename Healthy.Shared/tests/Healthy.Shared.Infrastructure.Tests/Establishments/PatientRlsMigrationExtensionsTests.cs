using Healthy.Shared.Infrastructure.Establishments;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class PatientRlsMigrationExtensionsTests
{
    private const string PatientPredicate = "\"patient_id\" = NULLIF(current_setting('app.patient_id', true), '')::uuid";

    [Fact]
    public void Given_Table_When_BuildingSql_Then_EnablesForcesAndCreatesPatientPolicy()
    {
        var sql = PatientRlsMigrationExtensions.BuildSql("consents");

        sql.ShouldContain("ALTER TABLE \"consents\" ENABLE ROW LEVEL SECURITY;");
        sql.ShouldContain("ALTER TABLE \"consents\" FORCE ROW LEVEL SECURITY;");
        sql.ShouldContain("CREATE POLICY patient_isolation ON \"consents\"");
        sql.ShouldContain(PatientPredicate);
        sql.ShouldNotContain("guardianships");
    }

    [Fact]
    public void Given_GuardiansIncluded_When_BuildingSql_Then_PredicateReadsTheGuardianshipsProjection()
    {
        var sql = PatientRlsMigrationExtensions.BuildSql("consents", includeGuardians: true);

        sql.ShouldContain(PatientPredicate);
        sql.ShouldContain("FROM guardianships g WHERE g.dependent_patient_id = \"consents\".\"patient_id\" AND g.removed_at IS NULL");
    }

    [Theory]
    [InlineData("consents; DROP TABLE x")]
    [InlineData("a\"b")]
    public void Given_InvalidIdentifier_When_BuildingSql_Then_Throws(string table) =>
        Should.Throw<ArgumentException>(() => PatientRlsMigrationExtensions.BuildSql(table));
}
