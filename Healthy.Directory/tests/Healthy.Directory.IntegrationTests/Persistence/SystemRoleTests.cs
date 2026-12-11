using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Persistence;

/// <summary>
/// Rôle système <c>healthy_directory_system</c> (D3) : il lit trois vues (file de vérification, établissements d'un professionnel, recherche de l'administrateur : RCT-12-20) et rien d'autre. Toute lecture d'un
/// contact, d'un site, d'un paramètre ou toute écriture est refusée par PostgreSQL (<c>42501</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SystemRoleTests(PostGisFixture postgis)
{
    private const string InsufficientPrivilege = "42501";

    [Fact]
    public async Task Given_DraftAndPendingEstablishments_When_ReadingThePendingView_Then_OnlyThePendingOneAppearsWithItsDocuments()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await database.SeedEstablishmentAsync("Brouillon");
        var pending = await database.SeedEstablishmentAsync("En attente", pending: true);

        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);
        await using var command = system.CreateCommand();
        command.CommandText = "SELECT \"EstablishmentId\", \"Name\", \"DocumentIds\" FROM pending_establishment_verifications";
        await using var reader = await command.ExecuteReaderAsync();

        (await reader.ReadAsync()).ShouldBeTrue();
        reader.GetGuid(0).ShouldBe(pending.EstablishmentId);
        reader.GetString(1).ShouldBe("En attente");
        reader.GetFieldValue<Guid[]>(2).ShouldBe([pending.DocumentId]);
        (await reader.ReadAsync()).ShouldBeFalse();
    }

    [Theory]
    [InlineData("SELECT \"Phone\" FROM \"Establishments\"")]
    [InlineData("SELECT \"AddressLine\" FROM \"Sites\"")]
    [InlineData("SELECT \"RejectionReason\" FROM \"Establishments\"")]
    [InlineData("UPDATE \"Establishments\" SET \"Kind\" = 'x'")]
    [InlineData("DELETE FROM \"Establishments\"")]
    [InlineData("INSERT INTO \"Establishments\" (\"Id\") VALUES (gen_random_uuid())")]
    [InlineData("SELECT \"LegalId\" FROM \"Establishments\"")]
    [InlineData("SELECT \"Id\" FROM \"Sites\"")]
    [InlineData("SELECT \"Id\" FROM \"EstablishmentSettings\"")]
    [InlineData("SELECT \"Roles\" FROM \"EstablishmentPractitioners\"")]
    [InlineData("SELECT \"MessageId\" FROM \"ProcessedIntegrationMessages\"")]
    [InlineData("UPDATE \"Establishments\" SET \"Name\" = 'x'")]
    [InlineData("DELETE FROM \"EstablishmentDocuments\"")]
    [InlineData("INSERT INTO \"ReferentialEntries\" (\"Kind\", \"Code\", \"Label\", \"Active\") VALUES ('specialties', 'x', 'x', true)")]
    public async Task Given_TheSystemRole_When_ReadingOrWritingAnythingElse_Then_PostgreSqlRefuses(string sql)
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await database.SeedEstablishmentAsync("Clinique", pending: true);
        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);

        var failure = await Should.ThrowAsync<PostgresException>(() => DirectoryDatabase.ExecuteAsync(system, sql));

        failure.SqlState.ShouldBe(InsufficientPrivilege);
    }

    // RCT-12-20 (extension de D3) : la politique « system_read_search » rend visibles tous les établissements non supprimés au rôle système, sur les seules colonnes accordées
    // (Id, Name, Status, Kind, SubmittedAt, CreatedAt, DeletedAt). Avant l'extension, seuls les établissements en attente l'étaient (assertion remplacée : 1 -> 2 non supprimés, 0 supprimé).
    [Fact]
    public async Task Given_TheSystemRole_When_ReadingTheBaseColumnsItIsGranted_Then_EveryNotDeletedEstablishmentIsVisibleAndDeletedOnesAreNot()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await database.SeedEstablishmentAsync("Brouillon");
        await database.SeedEstablishmentAsync("En attente", pending: true);
        var deleted = await database.SeedEstablishmentAsync("Supprime");
        await using (var admin = await DirectoryDatabase.OpenAsync(database.AdminConnectionString))
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"DeletedAt\" = now() WHERE \"Id\" = @id", ("id", deleted.EstablishmentId));
        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);

        (await DirectoryDatabase.ScalarAsync(system, "SELECT count(\"Id\") FROM \"Establishments\"")).ShouldBe(2);
        (await DirectoryDatabase.ScalarAsync(system, "SELECT count(\"Id\") FROM \"Establishments\" WHERE \"Status\" = 'pending_verification'")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_AdministratorsOfTwoEstablishments_When_ReadingTheSearchViewAsTheSystemRole_Then_BothAreVisibleWithOnlyIdentifierNameKindAndStatus()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var a = await database.SeedEstablishmentAsync("Clinique A");
        var b = await database.SeedEstablishmentAsync("Clinique B", pending: true);
        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);
        await using var command = system.CreateCommand();
        command.CommandText = "SELECT * FROM admin_establishment_search ORDER BY \"Name\"";
        await using var reader = await command.ExecuteReaderAsync();

        Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ShouldBe(["EstablishmentId", "Name", "Kind", "Status"]);
        (await reader.ReadAsync()).ShouldBeTrue();
        (reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)).ShouldBe((a.EstablishmentId, "Clinique A", "clinic", "draft"));
        (await reader.ReadAsync()).ShouldBeTrue();
        (reader.GetGuid(0), reader.GetString(3)).ShouldBe((b.EstablishmentId, "pending_verification"));
        (await reader.ReadAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ActiveAndRevokedMemberships_When_ReadingTheMembershipView_Then_OnlyActiveOnesOfTheProfessionalAreListed()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var first = await database.SeedEstablishmentAsync("Clinique 1");
        await database.SeedEstablishmentAsync("Clinique 2");

        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);
        (await DirectoryDatabase.ScalarAsync(system, "SELECT count(*) FROM practitioner_establishments WHERE \"ProfessionalId\" = @p", ("p", first.ProfessionalId))).ShouldBe(1);
        (await DirectoryDatabase.ScalarAsync(system, "SELECT count(*) FROM practitioner_establishments")).ShouldBe(2);
    }

    [Fact]
    public async Task Given_TheRealReaders_When_UsingTheSystemConnection_Then_TheQueueAndTheLookupAnswer()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var pending = await database.SeedEstablishmentAsync("En attente", pending: true);
        using var provider = BuildProvider(database);
        using var scope = provider.CreateScope();

        var page = await scope.ServiceProvider.GetRequiredService<IPendingVerificationReader>().ListAsync(1, 20, CancellationToken.None);
        var establishments = await scope.ServiceProvider.GetRequiredService<IPractitionerEstablishmentLookup>().GetEstablishmentIdsAsync(pending.ProfessionalId, CancellationToken.None);

        page.TotalCount.ShouldBe(1);
        page.Items.Single().SubjectId.ShouldBe(pending.EstablishmentId);
        page.Items.Single().DocumentIds.ShouldBe([pending.DocumentId]);
        establishments.ShouldBe([pending.EstablishmentId]);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_UsingTheRealSearchReader_Then_BothAreFoundAndTheApplicationRoleStillSeesNoneWithoutContext()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await database.SeedEstablishmentAsync("Clinique Alpha");
        await database.SeedEstablishmentAsync("Clinique Beta", pending: true);
        using var provider = BuildProvider(database);
        using var scope = provider.CreateScope();

        var found = await scope.ServiceProvider.GetRequiredService<IAdminEstablishmentSearchReader>().SearchAsync("clinique", 20, CancellationToken.None);

        found.Select(e => e.Name).ShouldBe(["Clinique Alpha", "Clinique Beta"]);
        await using var app = await DirectoryDatabase.OpenAsync(database.AppConnectionString);
        (await DirectoryDatabase.ScalarAsync(app, "SELECT count(*) FROM \"Establishments\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_UsingTheRealReaderByIds_Then_TheNamesAreFoundAndUnknownIdsAreAbsent()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var alpha = await database.SeedEstablishmentAsync("Clinique Alpha");
        var beta = await database.SeedEstablishmentAsync("Clinique Beta", pending: true);
        using var provider = BuildProvider(database);
        using var scope = provider.CreateScope();

        var found = await scope.ServiceProvider.GetRequiredService<IAdminEstablishmentSearchReader>()
            .GetByIdsAsync([beta.EstablishmentId, alpha.EstablishmentId, Guid.NewGuid()], CancellationToken.None);

        found.Select(e => (e.Id, e.Name, e.Status)).ShouldBe([(alpha.EstablishmentId, "Clinique Alpha", "draft"), (beta.EstablishmentId, "Clinique Beta", "pending_verification")]);
    }

    private static ServiceProvider BuildProvider(DirectoryDatabase database)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = database.AppConnectionString,
            ["ConnectionStrings:DirectorySystem"] = database.SystemConnectionString,
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["RabbitMQ:ExchangeName"] = "unused-exchange"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        Healthy.Directory.Infrastructure.DependencyInjection.AddInfrastructureServices(services, configuration);
        return services.BuildServiceProvider();
    }
}
