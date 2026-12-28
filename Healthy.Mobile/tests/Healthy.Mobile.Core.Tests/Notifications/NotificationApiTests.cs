using System.Net;
using System.Text.Json;
using Healthy.Mobile.Core.Notifications;
using Healthy.Mobile.Core.Tests.Appointments;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Notifications;

/// <summary>Adaptateur des notifications et des préférences sur le client généré.</summary>
public class NotificationApiTests
{
    private static (NotificationApi Api, RecordingHandler Http) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var http = new RecordingHandler(respond);
        return (new NotificationApi(http.Client()), http);
    }

    [Fact]
    public async Task Given_Notifications_When_Listed_Then_ReadStateAndLinksAreMapped()
    {
        var first = Guid.NewGuid();
        var appointment = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json($$"""
            {"items":[{"id":"{{first}}","title":"Confirmation","body":"RDV-1","appointmentId":"{{appointment}}","occurredAt":"2026-12-24T10:00:00Z","readAt":"2026-12-24T11:00:00Z"},{}],"totalCount":2}
            """));

        var result = await api.ListAsync();

        result.Value!.Items[0].ShouldBe(new NotificationModel(first, "Confirmation", "RDV-1", appointment, null, new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero), true));
        result.Value.Items[1].IsRead.ShouldBeFalse();
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/notifications");
    }

    [Fact]
    public async Task Given_ANotification_When_MarkedRead_Then_PatchOnItsRoute()
    {
        var id = Guid.NewGuid();
        var (api, http) = Create(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        (await api.MarkReadAsync(id)).IsSuccess.ShouldBeTrue();

        http.Requests.Single().Method.ShouldBe(HttpMethod.Patch);
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe($"/api/v1/notifications/{id}/read");
    }

    [Fact]
    public async Task Given_AnUnknownNotification_When_MarkedRead_Then_TheProblem()
    {
        var (api, _) = Create(_ => RecordingHandler.Problem(HttpStatusCode.NotFound, "notification.not_found"));

        (await api.MarkReadAsync(Guid.NewGuid())).Problem!.Code.ShouldBe("notification.not_found");
    }

    [Fact]
    public async Task Given_Preferences_When_ReadThenSaved_Then_TheBodyCarriesBothChoices()
    {
        var (api, http) = Create(request => RecordingHandler.Json(request.Method == HttpMethod.Get ? """{"reminders":false,"email":true}""" : """{"reminders":true,"email":false}"""));

        var read = await api.GetPreferencesAsync();
        var saved = await api.SavePreferencesAsync(new NotificationPreferencesModel(true, false));

        read.Value.ShouldBe(new NotificationPreferencesModel(false, true));
        saved.Value.ShouldBe(new NotificationPreferencesModel(true, false));
        using var body = JsonDocument.Parse(http.Bodies[1]);
        body.RootElement.GetProperty("email").GetBoolean().ShouldBeFalse();
        body.RootElement.GetProperty("reminders").GetBoolean().ShouldBeTrue();
        http.Requests[1].RequestUri!.AbsolutePath.ShouldBe("/api/v1/notification-preferences/me");
    }

    [Fact]
    public async Task Given_NoRecordedPreference_When_Read_Then_Defaults()
    {
        var (api, _) = Create(_ => RecordingHandler.Json("{}"));

        (await api.GetPreferencesAsync()).Value.ShouldBe(new NotificationPreferencesModel(true, true));
    }
}
