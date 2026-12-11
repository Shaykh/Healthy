using Healthy.Directory.Domain;
using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Directory.IntegrationTests.Infrastructure;

/// <summary>
/// Base <c>HealthyDirectory</c> de test : créée avec ses extensions, migrée par <c>healthy_migrator</c> (propriétaire, comme en production), puis lue et écrite
/// sous <c>healthy_app</c> (soumis à la RLS) ou <c>healthy_directory_system</c> (vues seulement).
/// </summary>
public sealed class DirectoryDatabase
{
    private DirectoryDatabase(string admin)
    {
        AdminConnectionString = admin;
        AppConnectionString = PostgreSqlFixture.ToAppConnectionString(admin);
        SystemConnectionString = PostGisFixture.ToDirectorySystemConnectionString(admin);
    }

    /// <summary>Superutilisateur du conteneur (hors RLS) : sert aux vérifications, jamais aux services.</summary>
    public string AdminConnectionString { get; }

    /// <summary>Rôle applicatif <c>healthy_app</c>, soumis à la RLS.</summary>
    public string AppConnectionString { get; }

    /// <summary>Rôle système <c>healthy_directory_system</c>.</summary>
    public string SystemConnectionString { get; }

    /// <summary>Crée la base, applique les migrations réelles (dont les données initiales) sous <c>healthy_migrator</c>.</summary>
    public static async Task<DirectoryDatabase> CreateAsync(PostGisFixture postgis)
    {
        var admin = await postgis.CreateGeoDatabaseAsync("directory_it");
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(admin), npgsql => npgsql.UseNetTopologySuite())
            .Options;
        await using (var migrator = new DirectoryDbContext(options))
        {
            await migrator.Database.MigrateAsync();
        }

        return new DirectoryDatabase(admin);
    }

    /// <summary>Contexte EF sous <c>healthy_app</c>, branché sur <paramref name="accessor"/> (filtre global et intercepteur de RLS).</summary>
    public DirectoryDbContext NewAppContext(EstablishmentContext accessor)
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseNpgsql(AppConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .AddInterceptors(new EstablishmentRlsConnectionInterceptor(accessor))
            .Options;
        return new DirectoryDbContext(options, accessor);
    }

    /// <summary>
    /// Crée un établissement et une ligne dans chaque table multi-établissements, sous le contexte de cet établissement, et renvoie son identifiant.
    /// <paramref name="pending"/> le soumet à la vérification.
    /// </summary>
    public async Task<SeededEstablishment> SeedEstablishmentAsync(string name, bool pending = false)
    {
        var accessor = new EstablishmentContext();
        await using var context = NewAppContext(accessor);
        var establishment = Establishment.Create(name, "clinic", "CI-LEGAL-" + Guid.NewGuid().ToString("N")[..6], "+2250700000000", "kc-owner").Value;
        var site = Site.Create(establishment.Id, "Site principal", "cocody", null, "Rue 12", "Face a la pharmacie", 5.36, -4.0, "{\"monday\":[\"08:00-17:00\"]}").Value;
        var settings = EstablishmentSettings.CreateDefault(establishment.Id, DateTime.UtcNow);
        var document = EstablishmentDocument.Create(Guid.NewGuid(), establishment.Id, EstablishmentDocument.AuthorisationKind);
        var professionalId = Guid.NewGuid();
        var practitioner = EstablishmentPractitioner.Create(Guid.NewGuid(), establishment.Id, professionalId, ["practitioner"], "active", DateTime.UtcNow);
        if (pending)
            establishment.Submit(true, true, DateTime.UtcNow).IsSuccess.ShouldBeTrueOrThrow();

        using (accessor.Use(establishment.Id))
        {
            context.Establishments.Add(establishment);
            context.Sites.Add(site);
            context.EstablishmentSettings.Add(settings);
            context.EstablishmentDocuments.Add(document);
            context.EstablishmentPractitioners.Add(practitioner);
            await context.SaveChangesAsync();
        }

        return new SeededEstablishment(establishment.Id, site.Id, settings.Id, document.Id, practitioner.Id, professionalId);
    }

    /// <summary>Ouvre une connexion brute sous <paramref name="connectionString"/> et positionne <c>app.establishment_id</c> (ou le vide si <see langword="null"/>).</summary>
    public static async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? establishmentId = null)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.establishment_id', @id, false)";
        command.Parameters.AddWithValue("id", establishmentId?.ToString() ?? string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    /// <summary>Exécute une requête scalaire entière.</summary>
    public static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>Exécute une commande et renvoie le nombre de lignes touchées.</summary>
    public static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return await command.ExecuteNonQueryAsync();
    }
}

/// <summary>Identifiants des lignes créées par <see cref="DirectoryDatabase.SeedEstablishmentAsync"/>.</summary>
public sealed record SeededEstablishment(Guid EstablishmentId, Guid SiteId, Guid SettingsId, Guid DocumentId, Guid PractitionerId, Guid ProfessionalId);

internal static class BoolAssertions
{
    public static void ShouldBeTrueOrThrow(this bool value)
    {
        if (!value)
            throw new InvalidOperationException("Test setup failed.");
    }
}
