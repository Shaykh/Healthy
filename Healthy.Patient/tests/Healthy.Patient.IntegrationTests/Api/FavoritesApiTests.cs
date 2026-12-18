using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Favoris (US-027, RG-028, D8) de bout en bout sur PostgreSQL sous <c>healthy_app</c> (donc sous RLS) : ajout, doublon, limite de 50, isolation entre deux patients, fiche dépublié renvoyée
/// indisponible, idempotence de <c>addFavorite</c> et anonymisation avec le compte. La projection est alimentée directement en base (aucun courtier dans ces tests).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class FavoritesApiTests(PostgreSqlFixture postgres)
{
    private const string Me = "/api/v1/patients/me";
    private const string Favorites = Me + "/favorites";
    private static int _counter = 900;

    private static string NextPhone() => "+22507" + Interlocked.Increment(ref _counter).ToString("D8");

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<TestCaller> RegisterAsync(AccountsApiHost host)
    {
        var caller = TestCaller.NewPatient(NextPhone());
        var response = await host.SendAsync(caller, HttpMethod.Put, Me, new { firstName = "Awa", lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return caller.WithId((await JsonAsync(response)).GetProperty("id").GetGuid());
    }

    private static async Task<Guid> PublishAsync(AccountsApiHost host, string kind = "professional", string name = "Dr Kouassi", bool published = true)
    {
        var id = Guid.NewGuid();
        await host.Database.SeedListingAsync(kind, id, name, published);
        return id;
    }

    [Fact]
    public async Task Given_PublishedProfessional_When_AddingListingAndRemoving_Then_TheLifecycleWorks()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var target = await PublishAsync(host);

        var created = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var body = await JsonAsync(created);
        body.GetProperty("displayName").GetString().ShouldBe("Dr Kouassi");
        body.GetProperty("available").GetBoolean().ShouldBeTrue();

        var list = await JsonAsync(await host.SendAsync(patient, HttpMethod.Get, Favorites));
        list.GetArrayLength().ShouldBe(1);
        list[0].GetProperty("targetId").GetGuid().ShouldBe(target);

        (await host.SendAsync(patient, HttpMethod.Delete, $"{Favorites}/{body.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await JsonAsync(await host.SendAsync(patient, HttpMethod.Get, Favorites))).GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Given_ExistingFavorite_When_AddingTheSameTarget_Then_409AlreadyExists()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var target = await PublishAsync(host);
        (await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var again = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await JsonAsync(again)).GetProperty("code").GetString().ShouldBe("patient.favorite_already_exists");
    }

    [Fact]
    public async Task Given_FiftyFavorites_When_AddingTheFiftyFirst_Then_409LimitReachedAndNothingIsAdded()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        for (var i = 0; i < 50; i++)
            await host.Database.SeedFavoriteAsync(patient.PatientId!.Value);
        var target = await PublishAsync(host);

        var refused = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await JsonAsync(refused)).GetProperty("code").GetString().ShouldBe("patient.favorite_limit_reached");
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM favorites WHERE \"PatientId\" = @p", ("p", patient.PatientId!.Value))).ShouldBe(50);
    }

    [Fact]
    public async Task Given_FortyNineFavorites_When_EightAddsRunConcurrently_Then_OnlyOneIsAddedAndTheLimitHolds()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        for (var i = 0; i < 49; i++)
            await host.Database.SeedFavoriteAsync(patient.PatientId!.Value);
        var targets = new List<Guid>();
        for (var i = 0; i < 8; i++)
            targets.Add(await PublishAsync(host, name: $"Dr {i}"));

        var responses = await Task.WhenAll(targets.Select(t => host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = t, targetKind = "professional" }, idempotent: true)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(7);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM favorites WHERE \"PatientId\" = @p", ("p", patient.PatientId!.Value))).ShouldBe(50);
    }

    [Fact]
    public async Task Given_TheSameTarget_When_EightAddsRunConcurrently_Then_OneIsCreatedAndTheOthersAre409NeverA500()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var target = await PublishAsync(host);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(7);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM favorites WHERE \"PatientId\" = @p", ("p", patient.PatientId!.Value))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_UnknownUnpublishedOrInvalidTargets_When_Adding_Then_404Or400()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var hidden = await PublishAsync(host, published: false);

        var unknown = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = Guid.NewGuid(), targetKind = "professional" }, idempotent: true);
        var unpublished = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = hidden, targetKind = "professional" }, idempotent: true);
        var invalid = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = Guid.NewGuid(), targetKind = "pharmacy" }, idempotent: true);

        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await JsonAsync(unknown)).GetProperty("code").GetString().ShouldBe("directory.not_found");
        unpublished.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(invalid)).GetProperty("code").GetString().ShouldBe("common.validation");
    }

    [Fact]
    public async Task Given_TwoPatients_When_BListsAndRemovesAsFavorite_Then_BSeesNothingAndGets404()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var a = await RegisterAsync(host);
        var b = await RegisterAsync(host);
        var target = await PublishAsync(host);
        var created = await host.SendAsync(a, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);
        var favoriteId = (await JsonAsync(created)).GetProperty("id").GetGuid();

        (await JsonAsync(await host.SendAsync(b, HttpMethod.Get, Favorites))).GetArrayLength().ShouldBe(0);
        (await host.SendAsync(b, HttpMethod.Delete, $"{Favorites}/{favoriteId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await JsonAsync(await host.SendAsync(a, HttpMethod.Get, Favorites))).GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Given_FavoriteWhoseListingBecomesUnpublished_When_Listing_Then_AvailableIsFalse()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var target = await PublishAsync(host);
        (await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        await using (var admin = await PatientDatabase.OpenAsync(host.Database.AdminConnectionString))
            await PatientDatabase.ExecuteAsync(admin, "UPDATE directory_listings SET \"Published\" = false WHERE \"TargetId\" = @t", ("t", target));
        var list = await JsonAsync(await host.SendAsync(patient, HttpMethod.Get, Favorites));

        list[0].GetProperty("available").GetBoolean().ShouldBeFalse();
        list[0].GetProperty("displayName").GetString().ShouldBe("Dr Kouassi");
    }

    [Fact]
    public async Task Given_NoIdempotencyKey_When_AddingAFavorite_Then_400()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var target = await PublishAsync(host);

        var response = await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_AccountDueForDeletion_When_TheTaskRuns_Then_TheFavoritesAreDeleted()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var patient = await RegisterAsync(host);
        var other = await RegisterAsync(host);
        var target = await PublishAsync(host);
        await host.SendAsync(patient, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);
        await host.SendAsync(other, HttpMethod.Post, Favorites, new { targetId = target, targetKind = "professional" }, idempotent: true);
        (await host.SendAsync(patient, HttpMethod.Post, $"{Me}/deletion-request")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        host.Clock.Advance(TimeSpan.FromDays(31));
        var runner = new AccountDeletionHostedService(
            host.Services.GetRequiredService<IServiceScopeFactory>(),
            host.Services.GetRequiredService<IEstablishmentContextAccessor>(),
            host.Clock,
            NullLogger<AccountDeletionHostedService>.Instance);
        (await runner.RunOnceAsync(default)).ShouldBe(1);

        (await host.Database.AdminScalarAsync("SELECT count(*) FROM favorites WHERE \"PatientId\" = @p", ("p", patient.PatientId!.Value))).ShouldBe(0);
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM favorites WHERE \"PatientId\" = @p", ("p", other.PatientId!.Value))).ShouldBe(1);
    }
}
