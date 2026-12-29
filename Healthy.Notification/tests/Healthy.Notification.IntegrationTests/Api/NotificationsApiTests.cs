using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Api;

/// <summary>
/// Routes patient des notifications et des préférences (US-045, US-046) sur PostgreSQL sous <c>healthy_app</c>. Remplace les scénarios des anciennes routes du personnel
/// (<c>/api/notifications</c>), retirées à l'itération 16.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationsApiTests(PostgreSqlFixture postgres)
{
    private const string Route = "/api/v1/notifications";
    private const string Preferences = "/api/v1/notification-preferences/me";

    private static AppNotification Seed(Guid patientId, DateTime occurredAt) =>
        AppNotification.Create(patientId, Guid.NewGuid(), "appointment_confirmed", "Titre", "Corps", occurredAt, Guid.NewGuid(), null);

    [Fact]
    public async Task Given_TwoPatients_When_ListingAndMarkingRead_Then_EachOnlyReachesHisOwn()
    {
        await using var host = await NotificationPatientApiHost.StartAsync(postgres);
        var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
        var older = Seed(me, DateTime.UtcNow.AddHours(-2));
        var newer = Seed(me, DateTime.UtcNow.AddHours(-1));
        var foreign = Seed(other, DateTime.UtcNow);
        await host.SeedAsync(older, newer, foreign);
        var client = host.CreateClient(me);

        var page = await client.GetFromJsonAsync<JsonElement>($"{Route}?page=1&pageSize=1");
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.GetProperty("unreadCount").GetInt32().ShouldBe(2);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(newer.Id);
        page.GetProperty("items")[0].GetProperty("kind").GetString().ShouldBe("appointment_confirmed");

        (await client.PatchAsync($"{Route}/{newer.Id}/read", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var read = await client.GetFromJsonAsync<JsonElement>($"{Route}?page=1&pageSize=1");
        read.GetProperty("items")[0].GetProperty("readAt").ValueKind.ShouldNotBe(JsonValueKind.Null);

        var refused = await client.PatchAsync($"{Route}/{foreign.Id}/read", null);
        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await refused.Content.ReadAsStringAsync()).ShouldContain("notification.not_found");
    }

    [Fact]
    public async Task Given_Patient_When_UpdatingPreferences_Then_TheyArePersisted()
    {
        await using var host = await NotificationPatientApiHost.StartAsync(postgres);
        var client = host.CreateClient(Guid.NewGuid());

        var defaults = await client.GetFromJsonAsync<JsonElement>(Preferences);
        defaults.GetProperty("reminders").GetBoolean().ShouldBeTrue();
        defaults.GetProperty("email").GetBoolean().ShouldBeTrue();

        (await client.PutAsJsonAsync(Preferences, new { reminders = false, email = false })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PutAsJsonAsync(Preferences, new { reminders = false, email = true })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await client.GetFromJsonAsync<JsonElement>(Preferences);
        saved.GetProperty("reminders").GetBoolean().ShouldBeFalse();
        saved.GetProperty("email").GetBoolean().ShouldBeTrue();

        var incomplete = await client.PutAsJsonAsync(Preferences, new { reminders = true });
        incomplete.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await incomplete.Content.ReadAsStringAsync()).ShouldContain("notification.invalid_preferences");
    }

    [Fact]
    public async Task Given_AccountWithoutPatient_Or_Anonymous_When_Calling_Then_EmptyForbiddenOrUnauthorized()
    {
        await using var host = await NotificationPatientApiHost.StartAsync(postgres);
        var staff = host.CreateClient(null);
        var anonymous = host.CreateClient(null, anonymous: true);

        (await staff.GetFromJsonAsync<JsonElement>(Route)).GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await staff.GetAsync(Preferences)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.GetAsync(Route)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(Preferences)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PatchAsync($"{Route}/{Guid.NewGuid()}/read", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("page=1&pageSize=100", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("page=0&pageSize=10", HttpStatusCode.BadRequest)]
    public async Task Given_PaginationParameters_When_Listing_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await NotificationPatientApiHost.StartAsync(postgres);

        var response = await host.CreateClient(Guid.NewGuid()).GetAsync($"{Route}?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }
}
