using System.Net;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Notifications (<c>docs/SECURITE.md</c> § 3, POL-006) : succès si le rôle est autorisé, 403 sinon (y compris <c>user</c>), 401 en anonyme (CT-03-003 et CT-03-004).
/// La lecture testée est <c>GET /api/notifications</c> ; l'écriture testée est <c>PATCH /api/notifications/{id}/read</c> (l'API n'expose ni création ni suppression).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationsAuthorizationTests(PostgreSqlFixture postgres)
{
    private static NotificationEntity NewNotification(Guid targetId)
        => NotificationEntity.Create(targetId, "Patient", "Titre", "Corps", "InvoiceCreated", "Billing", null);

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.OK)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.OK)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetNotifications_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync($"/api/notifications?targetId={Guid.NewGuid()}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.NoContent)]
    [InlineData(Roles.Doctor, HttpStatusCode.NoContent)]
    [InlineData(Roles.Nurse, HttpStatusCode.NoContent)]
    [InlineData(Roles.Receptionist, HttpStatusCode.NoContent)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.NoContent)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PatchNotificationRead_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await NotificationApiHost.StartAsync(postgres, role);
        var notification = NewNotification(Guid.NewGuid());
        await host.SeedAsync(notification);

        var response = await host.Client.PatchAsync($"/api/notifications/{notification.Id}/read", null);

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetNotifications_Then_401()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync($"/api/notifications?targetId={Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PatchNotificationRead_Then_401()
    {
        await using var host = await NotificationApiHost.StartAsync(postgres);

        var response = await host.Client.PatchAsync($"/api/notifications/{Guid.NewGuid()}/read", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
