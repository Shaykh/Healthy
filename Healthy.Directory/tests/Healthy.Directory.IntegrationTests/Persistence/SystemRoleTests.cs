using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Persistence;

/// <summary>
/// Rôle système <c>healthy_directory_system</c> (D3) : il lit deux vues (file de vérification, établissements d'un professionnel) et rien d'autre. Toute lecture d'un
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

    [Fact]
    public async Task Given_TheSystemRole_When_ReadingTheBaseColumnsItIsGranted_Then_OnlyPendingEstablishmentsAreVisible()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await database.SeedEstablishmentAsync("Brouillon");
        await database.SeedEstablishmentAsync("En attente", pending: true);
        await using var system = await DirectoryDatabase.OpenAsync(database.SystemConnectionString);

        (await DirectoryDatabase.ScalarAsync(system, "SELECT count(\"Id\") FROM \"Establishments\"")).ShouldBe(1);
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
