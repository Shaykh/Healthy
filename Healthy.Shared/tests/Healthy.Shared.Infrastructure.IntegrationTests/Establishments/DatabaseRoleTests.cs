using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Establishments;

/// <summary>CT-09-002 : le rôle applicatif n'est ni superutilisateur, ni <c>BYPASSRLS</c>, ni propriétaire d'une table ; la RLS est active et forcée.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class DatabaseRoleTests(PostgreSqlFixture postgres)
{
    [Fact]
    public async Task Given_AppRole_When_ReadingItsAttributes_Then_NeitherSuperuserNorBypassRls()
    {
        await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            "SELECT current_user, rolsuper, rolbypassrls, rolcreatedb, rolcreaterole FROM pg_roles WHERE rolname = current_user", connection);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).ShouldBeTrue();

        reader.GetString(0).ShouldBe(PostgreSqlFixture.AppRole);
        reader.GetBoolean(1).ShouldBeFalse("healthy_app must not be a superuser");
        reader.GetBoolean(2).ShouldBeFalse("healthy_app must not have BYPASSRLS");
        reader.GetBoolean(3).ShouldBeFalse();
        reader.GetBoolean(4).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_ListingTableOwners_Then_AppRoleOwnsNoTableAndMigratorOwnsThemAll()
    {
        var harness = await IsolationHarness.CreateAsync(postgres, "role_owner");

        await using var connection = new NpgsqlConnection(harness.SuperuserConnectionString);
        await connection.OpenAsync();

        (await ScalarAsync(connection, $"SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tableowner = '{PostgreSqlFixture.AppRole}'"))
            .ShouldBe(0L, "healthy_app must own no table (an owner would escape the RLS)");
        (await ScalarAsync(connection, $"SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tableowner <> '{PostgreSqlFixture.MigratorRole}'"))
            .ShouldBe(0L, "every table is owned by healthy_migrator");
        (await ScalarAsync(connection, "SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tablename = 'isolation_items'"))
            .ShouldBe(1L);
    }

    [Fact]
    public async Task Given_IsolationTable_When_ReadingPolicyState_Then_RlsIsEnabledForcedAndTheNullifPolicyExists()
    {
        var harness = await IsolationHarness.CreateAsync(postgres, "role_policy");

        await using var connection = new NpgsqlConnection(harness.SuperuserConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            "SELECT relrowsecurity, relforcerowsecurity FROM pg_class WHERE relname = 'isolation_items'", connection);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).ShouldBeTrue();
        reader.GetBoolean(0).ShouldBeTrue("ENABLE ROW LEVEL SECURITY");
        reader.GetBoolean(1).ShouldBeTrue("FORCE ROW LEVEL SECURITY");
        await reader.CloseAsync();

        await using var policy = new NpgsqlCommand(
            "SELECT qual, with_check FROM pg_policies WHERE tablename = 'isolation_items' AND policyname = 'establishment_isolation'", connection);
        await using var policyReader = await policy.ExecuteReaderAsync();
        (await policyReader.ReadAsync()).ShouldBeTrue("the establishment_isolation policy must exist");
        policyReader.GetString(0).ShouldContain("nullif");
        policyReader.GetString(1).ShouldNotBeNullOrEmpty("WITH CHECK is declared explicitly");
    }

    [Fact]
    public async Task Given_AppRole_When_CreatingATable_Then_PermissionDenied()
    {
        var harness = await IsolationHarness.CreateAsync(postgres, "role_ddl");

        await using var connection = new NpgsqlConnection(harness.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE TABLE should_not_exist (id int)", connection);

        var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        exception.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    private static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
