using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Shouldly;
using static Healthy.Compliance.IntegrationTests.Infrastructure.ComplianceTestSupport;

namespace Healthy.Compliance.IntegrationTests.Api;

/// <summary>
/// Catalogue de couverture CMU (itération 14, D9) sur PostgreSQL : lecture anonyme et <c>404</c> avant import, refus sans <c>platform_admin</c>, import,
/// remplacement atomique avec conservation des versions, rejeu idempotent, événement de l'outbox et ligne du journal d'audit.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class CoverageCatalogApiTests(PostgreSqlFixture postgres)
{
    private sealed record Started(ComplianceApiFactory Factory, string Admin);

    private async Task<Started> StartAsync()
    {
        var admin = await postgres.CreateDatabaseAsync("compliance_coverage_it");
        var factory = new ComplianceApiFactory(
            PostgreSqlFixture.ToAppConnectionString(admin), string.Empty, string.Empty, migrationConnectionString: PostgreSqlFixture.ToMigratorConnectionString(admin));
        await factory.MigrateDatabaseAsync();
        return new Started(factory, admin);
    }

    private static object Body(string source = "recette, fictif", string? referenceDate = "2026-12-01", Guid? establishment = null) => new
    {
        source,
        referenceDate,
        coveredServices = new[] { new { code = "CONSULT-GEN", label = "Consultation", patientShareRate = 0.1 } },
        conventionedEstablishmentIds = new[] { establishment ?? Guid.NewGuid() }
    };

    private static HttpRequestMessage Put(object body, Guid? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/admin/coverage/catalog") { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return request;
    }

    [Fact]
    public async Task Given_NothingImported_When_ReadingAnonymously_Then_404WithStableCode()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;

        var response = await started.Factory.CreateClient().GetAsync("/api/v1/coverage/catalog");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldContain("compliance.coverage_catalog_missing");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("verifier")]
    [InlineData("support")]
    public async Task Given_NoPlatformAdminRole_When_Importing_Then_RefusedAndNothingStored(string? role)
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var client = started.Factory.CreateClient();
        if (role is not null)
            client.AsPlatform(role);

        var response = await client.SendAsync(Put(Body()));

        response.StatusCode.ShouldBe(role is null ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM coverage_catalog_versions")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_PlatformAdmin_When_Importing_Then_ServedAnonymouslyWithUpdatedAtAuditedAndEventQueued()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var establishment = Guid.NewGuid();

        var imported = await started.Factory.CreateClient().AsPlatform("platform_admin", "kc-admin-1").SendAsync(Put(Body(establishment: establishment)));

        imported.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = await started.Factory.CreateClient().GetAsync("/api/v1/coverage/catalog");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = JsonDocument.Parse(await read.Content.ReadAsStringAsync()).RootElement;
        json.GetProperty("source").GetString().ShouldBe("recette, fictif");
        json.GetProperty("referenceDate").GetString().ShouldBe("2026-12-01");
        json.GetProperty("updatedAt").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
        json.GetProperty("conventionedEstablishmentIds")[0].GetGuid().ShouldBe(establishment);
        json.GetProperty("coveredServices")[0].GetProperty("patientShareRate").GetDecimal().ShouldBe(0.1m);

        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM admin_audit_log WHERE action = 'import-coverage-catalog' AND actor_id = 'kc-admin-1'")).ShouldBe(1);
        var payload = await ScalarAsync<string>(started.Admin, "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.coverage-catalog-imported'");
        payload.ShouldContain(establishment.ToString());
    }

    [Fact]
    public async Task Given_SecondImport_When_Reading_Then_NewVersionInForceAndOldOneKept()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var admin = started.Factory.CreateClient().AsPlatform("platform_admin", "kc-admin-1");

        (await admin.SendAsync(Put(Body(source: "premier")))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.SendAsync(Put(Body(source: "second")))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var read = JsonDocument.Parse(await started.Factory.CreateClient().GetStringAsync("/api/v1/coverage/catalog")).RootElement;
        read.GetProperty("source").GetString().ShouldBe("second");
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM coverage_catalog_versions")).ShouldBe(2);

        var versions = JsonDocument.Parse(await admin.GetStringAsync("/api/v1/admin/coverage/catalog/versions")).RootElement;
        versions.GetArrayLength().ShouldBe(2);
        versions[0].GetProperty("source").GetString().ShouldBe("second");
        versions[0].GetProperty("current").GetBoolean().ShouldBeTrue();
        versions[0].GetProperty("importedBy").GetString().ShouldBe("kc-admin-1");
        versions[1].GetProperty("current").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Given_InvalidSecondImport_When_Importing_Then_400AndPreviousVersionStaysInForce()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var admin = started.Factory.CreateClient().AsPlatform("platform_admin");
        (await admin.SendAsync(Put(Body(source: "valide")))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await admin.SendAsync(Put(Body(source: "invalide", referenceDate: "2999-01-01")));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("compliance.invalid_coverage_catalog");
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM coverage_catalog_versions")).ShouldBe(1);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM admin_audit_log WHERE action = 'import-coverage-catalog'")).ShouldBe(1);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.coverage-catalog-imported'")).ShouldBe(1);
        JsonDocument.Parse(await started.Factory.CreateClient().GetStringAsync("/api/v1/coverage/catalog")).RootElement.GetProperty("source").GetString().ShouldBe("valide");
    }

    [Fact]
    public async Task Given_SameIdempotencyKey_When_ImportingTwice_Then_SingleVersion()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var admin = started.Factory.CreateClient().AsPlatform("platform_admin");
        var key = Guid.NewGuid();

        var body = Body();
        var first = await admin.SendAsync(Put(body, key));
        var replay = await admin.SendAsync(Put(body, key));

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM coverage_catalog_versions")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_NonAdmin_When_ListingVersions_Then_Refused()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;

        (await started.Factory.CreateClient().AsPlatform("verifier").GetAsync("/api/v1/admin/coverage/catalog/versions")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
