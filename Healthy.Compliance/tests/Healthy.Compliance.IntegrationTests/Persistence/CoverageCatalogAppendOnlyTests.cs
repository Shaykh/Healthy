using Healthy.Compliance.Infrastructure.Persistence;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Compliance.IntegrationTests.Persistence;

/// <summary>
/// D9 : les versions du catalogue CMU sont en ajout seul pour le rôle <c>healthy_app</c> (REVOKE UPDATE, DELETE, TRUNCATE de la migration <c>CoverageCatalog</c>) ;
/// la table n'est pas sous RLS (lecture anonyme), exception figée par la liste des tables publiques.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class CoverageCatalogAppendOnlyTests(PostgreSqlFixture postgres)
{
    [Fact]
    public async Task Given_AppRole_When_ModifyingCatalogVersions_Then_OnlyInsertAndSelectAreAllowed()
    {
        var superuser = await postgres.CreateDatabaseAsync("compliance_catalog_it");
        await PostgreSqlFixture.MigrateAsync<ComplianceDbContext>(
            PostgreSqlFixture.ToMigratorConnectionString(superuser), options => new ComplianceDbContext(options));

        await using var app = new NpgsqlConnection(PostgreSqlFixture.ToAppConnectionString(superuser));
        await app.OpenAsync();

        await using (var insert = new NpgsqlCommand(
            "INSERT INTO coverage_catalog_versions (id, source, reference_date, imported_at, imported_by, conventioned_establishment_ids, created_at, updated_at) " +
            "VALUES (@id, 'test', current_date, now(), 'actor', ARRAY[]::uuid[], now(), now())", app))
        {
            insert.Parameters.AddWithValue("id", Guid.NewGuid());
            (await insert.ExecuteNonQueryAsync()).ShouldBe(1);
        }

        foreach (var statement in new[]
        {
            "UPDATE coverage_catalog_versions SET source = 'x'", "DELETE FROM coverage_catalog_versions", "TRUNCATE coverage_catalog_versions",
            "UPDATE coverage_catalog_services SET label = 'x'", "DELETE FROM coverage_catalog_services"
        })
        {
            await using var command = new NpgsqlCommand(statement, app);
            var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            exception.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege, statement);
        }
    }
}
