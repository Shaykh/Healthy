using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.Application.Commands.RepublishProfiles;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>Rattrapage <c>republish-profiles</c> (itération 16) sur PostgreSQL, API sous <c>healthy_app</c> : la RLS laisse relire comptes et personnes à charge.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class RepublishProfilesTests(PostgreSqlFixture postgres)
{
    private const string Me = "/api/v1/patients/me";

    private static async Task<Guid> IdAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

    [Fact]
    public async Task Given_AnAccountAndADependent_When_Republishing_Then_BothAreWrittenWithoutRegisteringAgain()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var parent = TestCaller.NewPatient("+2250700990001");
        var created = await host.SendAsync(parent, HttpMethod.Put, Me, new { firstName = "Awa", lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        parent = parent.WithId(await IdAsync(created));
        var child = await host.SendAsync(
            parent, HttpMethod.Post, $"{Me}/dependents",
            new { firstName = "Fanta", lastName = "Kone", dateOfBirth = DateTime.UtcNow.AddYears(-3).ToString("yyyy-MM-dd"), relationship = "parent", legalRepresentative = true },
            idempotent: true);
        child.StatusCode.ShouldBe(HttpStatusCode.Created, await child.Content.ReadAsStringAsync());
        var childId = await IdAsync(child);

        await using var scope = host.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RepublishProfilesCommand, Result<int>>>();
        var result = await handler.HandleAsync(new RepublishProfilesCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
        (await host.Database.OutboxPayloadsAsync("patient.registered")).Count.ShouldBe(1);
        var profile = (await host.Database.OutboxPayloadsAsync("patient.profile-updated")).ShouldHaveSingleItem();
        profile.ShouldContain(parent.PatientId!.Value.ToString());
        var dependents = await host.Database.OutboxPayloadsAsync("patient.dependent-added");
        dependents.Count.ShouldBe(2);
        var republished = JsonDocument.Parse(dependents[1]).RootElement;
        var missing = republished.EnumerateObject().Single(p => string.Equals(p.Name, "missingFields", StringComparison.OrdinalIgnoreCase)).Value;
        missing.EnumerateArray().Select(v => v.GetString()).ShouldBe(["gender"]);
        dependents[1].ShouldContain(childId.ToString());
    }
}
