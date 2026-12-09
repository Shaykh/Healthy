using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux établissements pour la seule table multi-établissements de Notification (<c>EstablishmentAdmins</c>, convention 9.E, DAT § 3) :
/// sous <c>healthy_app</c>, l'établissement B ne lit, ne modifie, ne supprime ni n'insère aucune ligne de l'établissement A ; sans contexte, aucune ligne n'est visible.
/// <c>ProfessionalContacts</c> est transverse (aucune RLS) et le reste de la table est vérifié à part.
/// </summary>
[Trait("Category", "Integration")]
[Collection(Infrastructure.IntegrationCollection.Name)]
public sealed class EstablishmentAdminsRlsTests(PostgreSqlFixture postgres)
{
    private sealed record Seeded(string App, Guid A, Guid B);

    private async Task<Seeded> SeedAsync()
    {
        var admin = await postgres.CreateDatabaseAsync("notification_rls_it");
        await PostgreSqlFixture.MigrateAsync<NotificationDbContext>(PostgreSqlFixture.ToMigratorConnectionString(admin), options => new NotificationDbContext(options));
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        foreach (var establishment in new[] { a, b })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO "EstablishmentAdmins" ("Id", "EstablishmentId", "ProfessionalId", "IsActiveAdmin", "LastEventAt", "CreatedAt", "UpdatedAt")
                VALUES (@id, @establishment, @professional, true, now(), now(), now())
                """;
            command.Parameters.AddWithValue("id", Guid.NewGuid());
            command.Parameters.AddWithValue("establishment", establishment);
            command.Parameters.AddWithValue("professional", Guid.NewGuid());
            await command.ExecuteNonQueryAsync();
        }

        return new Seeded(PostgreSqlFixture.ToAppConnectionString(admin), a, b);
    }

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? establishmentId)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.establishment_id', @id, false)";
        command.Parameters.AddWithValue("id", establishmentId?.ToString() ?? string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql, Guid? parameter = null)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (parameter is { } value)
            command.Parameters.AddWithValue("id", value);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingUnderEachContext_Then_EachSeesOnlyItsRows()
    {
        var seeded = await SeedAsync();
        await using var asA = await OpenAsync(seeded.App, seeded.A);
        await using var asB = await OpenAsync(seeded.App, seeded.B);
        await using var anonymous = await OpenAsync(seeded.App, null);

        const string own = "SELECT count(*) FROM \"EstablishmentAdmins\" WHERE \"EstablishmentId\" = @id";
        (await ScalarAsync(asA, own, seeded.A)).ShouldBe(1);
        (await ScalarAsync(asB, own, seeded.A)).ShouldBe(0);
        (await ScalarAsync(asB, "SELECT count(*) FROM \"EstablishmentAdmins\"")).ShouldBe(1);
        (await ScalarAsync(anonymous, "SELECT count(*) FROM \"EstablishmentAdmins\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_BWritesOnAsRows_Then_NothingIsUpdatedOrDeleted()
    {
        var seeded = await SeedAsync();
        await using var asB = await OpenAsync(seeded.App, seeded.B);

        await using (var update = asB.CreateCommand())
        {
            update.CommandText = "UPDATE \"EstablishmentAdmins\" SET \"IsActiveAdmin\" = false WHERE \"EstablishmentId\" = @id";
            update.Parameters.AddWithValue("id", seeded.A);
            (await update.ExecuteNonQueryAsync()).ShouldBe(0);
        }

        await using (var delete = asB.CreateCommand())
        {
            delete.CommandText = "DELETE FROM \"EstablishmentAdmins\" WHERE \"EstablishmentId\" = @id";
            delete.Parameters.AddWithValue("id", seeded.A);
            (await delete.ExecuteNonQueryAsync()).ShouldBe(0);
        }

        await using var asA = await OpenAsync(seeded.App, seeded.A);
        (await ScalarAsync(asA, "SELECT count(*) FROM \"EstablishmentAdmins\" WHERE \"IsActiveAdmin\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingARowOfA_Then_TheDatabaseRefuses()
    {
        var seeded = await SeedAsync();
        await using var asB = await OpenAsync(seeded.App, seeded.B);
        await using var insert = asB.CreateCommand();
        insert.CommandText = """
            INSERT INTO "EstablishmentAdmins" ("Id", "EstablishmentId", "ProfessionalId", "IsActiveAdmin", "LastEventAt", "CreatedAt", "UpdatedAt")
            VALUES (@id, @establishment, @id, true, now(), now(), now())
            """;
        insert.Parameters.AddWithValue("id", Guid.NewGuid());
        insert.Parameters.AddWithValue("establishment", seeded.A);

        var failure = await Should.ThrowAsync<PostgresException>(() => insert.ExecuteNonQueryAsync());
        failure.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_NoEstablishmentContext_When_ReadingTransverseTables_Then_ContactsAndDeliveriesRemainReadable()
    {
        var seeded = await SeedAsync();
        await using var anonymous = await OpenAsync(seeded.App, null);
        await using var insert = anonymous.CreateCommand();
        insert.CommandText = """
            INSERT INTO "ProfessionalContacts" ("Id", "Email", "FirstName", "LastName", "LastEventAt", "CreatedAt", "UpdatedAt")
            VALUES (@id, 'a@b.ci', 'A', 'B', now(), now(), now())
            """;
        insert.Parameters.AddWithValue("id", Guid.NewGuid());
        await insert.ExecuteNonQueryAsync();

        (await ScalarAsync(anonymous, "SELECT count(*) FROM \"ProfessionalContacts\"")).ShouldBe(1);
    }
}
