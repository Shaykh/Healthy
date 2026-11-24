using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.IntegrationTests.Api;

/// <summary>
/// Scénarios des endpoints Notifications sur PostgreSQL (itération 03, tâche 6, partie B ; décision D8).
/// Les notifications sont insérées par le <c>DbContext</c> : l'API n'expose ni création ni suppression. L'API est démarrée sans courtier.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationsApiTests(PostgreSqlFixture postgres)
{
    private static NotificationEntity NewNotification(Guid targetId, string type = "InvoiceCreated", DateTime? occurredAt = null)
        => NotificationEntity.Create(targetId, "Patient", $"Titre {type}", "Corps", type, "Billing", Guid.NewGuid(), occurredAt);

    /// <summary>CT-03-002 : lecture par id, liste paginée filtrée, marquage comme lue, filtre « non lues ».</summary>
    [Fact]
    public async Task Given_SeededNotifications_When_RunningScenario_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, Roles.Receptionist);
        var client = host.Client;
        var targetId = Guid.NewGuid();
        var first = NewNotification(targetId, "InvoiceCreated", DateTime.UtcNow.AddMinutes(-2));
        var second = NewNotification(targetId, "AppointmentCancelled", DateTime.UtcNow.AddMinutes(-1));
        await host.SeedAsync(first, second, NewNotification(Guid.NewGuid()));

        var read = await client.GetAsync($"/api/notifications/{first.Id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await read.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("targetId").GetGuid().ShouldBe(targetId);
        body.GetProperty("type").GetString().ShouldBe("InvoiceCreated");
        body.GetProperty("readAt").ValueKind.ShouldBe(JsonValueKind.Null);

        var list = await client.GetAsync($"/api/notifications?targetId={targetId}&page=1&pageSize=1");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.GetProperty("pageSize").GetInt32().ShouldBe(1);
        page.GetProperty("items").GetArrayLength().ShouldBe(1);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(second.Id); // plus récente d'abord

        var byType = await client.GetFromJsonAsync<JsonElement>($"/api/notifications?targetId={targetId}&type=AppointmentCancelled");
        byType.GetProperty("totalCount").GetInt32().ShouldBe(1);

        var patched = await client.PatchAsync($"/api/notifications/{first.Id}/read", null);
        patched.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<JsonElement>($"/api/notifications/{first.Id}")).GetProperty("readAt").ValueKind.ShouldNotBe(JsonValueKind.Null);

        var unread = await client.GetFromJsonAsync<JsonElement>($"/api/notifications?targetId={targetId}&unreadOnly=true");
        unread.GetProperty("totalCount").GetInt32().ShouldBe(1);
        unread.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(second.Id);
    }

    /// <summary>Bornes de pagination : 1 et 100 acceptés ; 0, 101 et page 0 rejetés.</summary>
    [Theory]
    [InlineData("page=1&pageSize=1", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=100", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("page=0&pageSize=10", HttpStatusCode.BadRequest)]
    public async Task Given_PaginationParameters_When_GetNotifications_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/notifications?targetId={Guid.NewGuid()}&{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetNotification_Then_404ProblemJson()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/notifications/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_PatchNotificationRead_Then_404ProblemJson()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.PatchAsync($"/api/notifications/{Guid.NewGuid()}/read", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_MissingTargetId_When_GetNotifications_Then_400ProblemJson()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync("/api/notifications");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
