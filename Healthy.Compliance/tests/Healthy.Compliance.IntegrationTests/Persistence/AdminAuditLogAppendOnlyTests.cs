using Healthy.Compliance.Infrastructure.Persistence;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Compliance.IntegrationTests.Persistence;

/// <summary>
/// D14 : <c>admin_audit_log</c> est en ajout seul pour le rôle <c>healthy_app</c> (REVOKE UPDATE, DELETE, TRUNCATE de la migration),
/// vérifié sur une base réelle migrée par <c>healthy_migrator</c> puis lue et écrite sous <c>healthy_app</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AdminAuditLogAppendOnlyTests(PostgreSqlFixture postgres)
{
    private const string Insert =
        "INSERT INTO admin_audit_log (id, actor_id, actor_roles, action, subject_kind, subject_id, occurred_at, recorded_at, source, source_event_id) " +
        "VALUES (@id, 'actor', ARRAY['verifier'], 'verify', 'professional', 'p-1', now(), now(), 'staff', @event)";

    /// <summary>INSERT et SELECT passent ; UPDATE, DELETE et TRUNCATE sont refusés (42501).</summary>
    [Fact]
    public async Task Given_AppRole_When_ModifyingAuditLog_Then_OnlyInsertAndSelectAreAllowed()
    {
        var superuser = await postgres.CreateDatabaseAsync("compliance_audit_it");
        await PostgreSqlFixture.MigrateAsync<ComplianceDbContext>(
            PostgreSqlFixture.ToMigratorConnectionString(superuser), options => new ComplianceDbContext(options));

        await using var app = new NpgsqlConnection(PostgreSqlFixture.ToAppConnectionString(superuser));
        await app.OpenAsync();

        await using (var insert = new NpgsqlCommand(Insert, app))
        {
            insert.Parameters.AddWithValue("id", Guid.NewGuid());
            insert.Parameters.AddWithValue("event", Guid.NewGuid());
            (await insert.ExecuteNonQueryAsync()).ShouldBe(1);
        }

        await using (var select = new NpgsqlCommand("SELECT count(*) FROM admin_audit_log", app))
            ((long)(await select.ExecuteScalarAsync())!).ShouldBe(1);

        foreach (var statement in new[] { "UPDATE admin_audit_log SET reason = 'x'", "DELETE FROM admin_audit_log", "TRUNCATE admin_audit_log" })
        {
            await using var command = new NpgsqlCommand(statement, app);
            var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            exception.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege, statement);
        }
    }
}
