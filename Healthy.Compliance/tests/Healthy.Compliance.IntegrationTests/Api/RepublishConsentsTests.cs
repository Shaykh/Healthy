using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Compliance.Application.Commands.RepublishConsents;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static Healthy.Compliance.IntegrationTests.Infrastructure.ComplianceTestSupport;

namespace Healthy.Compliance.IntegrationTests.Api;

/// <summary>
/// Rattrapage <c>republish-consents</c> (itération 16) sur PostgreSQL, sous <c>healthy_app</c> : la fonction <c>compliance_patients_with_active_consent</c> et la RLS
/// <c>patient_isolation</c> laissent le rattrapage relire les seuls consentements au traitement des données en vigueur.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class RepublishConsentsTests(PostgreSqlFixture postgres)
{
    private const string CountSql = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.consent-granted'";

    private static async Task<Guid> GrantAsync(HttpClient client, string kind)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/consents") { Content = JsonContent.Create(new { kind, version = "2026-12" }) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response = await client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Given_ActiveAndRevokedConsents_When_Republishing_Then_OnlyDataProcessingInForceIsWrittenAgain()
    {
        var admin = await postgres.CreateDatabaseAsync("compliance_republish_it");
        await using var factory = new ComplianceApiFactory(
            PostgreSqlFixture.ToAppConnectionString(admin), migrationConnectionString: PostgreSqlFixture.ToMigratorConnectionString(admin));
        await factory.MigrateDatabaseAsync();

        var active = Guid.NewGuid();
        var activeClient = factory.CreateClient().AsPatient(active);
        await GrantAsync(activeClient, "terms_of_use");
        var consentId = await GrantAsync(activeClient, "data_processing");
        var revoked = factory.CreateClient().AsPatient(Guid.NewGuid());
        var revokedId = await GrantAsync(revoked, "data_processing");
        (await revoked.PostAsync($"/api/v1/consents/{revokedId}/revoke", null)).IsSuccessStatusCode.ShouldBeTrue();
        var before = await ScalarAsync<long>(admin, CountSql);

        await using var scope = factory.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RepublishConsentsCommand, Result<int>>>();
        var result = await handler.HandleAsync(new RepublishConsentsCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(1);
        (await ScalarAsync<long>(admin, CountSql)).ShouldBe(before + 1);
        var payload = await ScalarAsync<string>(
            admin, "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.consent-granted' ORDER BY \"CreatedAtUtc\" DESC LIMIT 1");
        payload.ShouldContain(consentId.ToString());
        payload.ShouldContain(active.ToString());
    }
}
