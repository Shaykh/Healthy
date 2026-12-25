using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Notifications;

/// <summary>Notification de l'application (US-046).</summary>
public sealed record NotificationModel(Guid Id, string Title, string Body, Guid? AppointmentId, Guid? WaitlistOfferId, DateTimeOffset? OccurredAt, bool IsRead);

/// <summary>Page de notifications.</summary>
public sealed record NotificationPage(IReadOnlyList<NotificationModel> Items, int TotalCount);

/// <summary>Préférences non obligatoires (RG-049) ; les SMS de confirmation, d'annulation et de déplacement ne sont pas des préférences.</summary>
public sealed record NotificationPreferencesModel(bool Reminders, bool Email);

/// <summary>Appels des notifications et des préférences ; les erreurs sont rendues en <see cref="ApiResult"/>.</summary>
public interface INotificationApi
{
    /// <summary><c>listMyNotifications</c>.</summary>
    Task<ApiResult<NotificationPage>> ListAsync(int page = 1, CancellationToken cancellationToken = default);

    /// <summary><c>markNotificationRead</c>.</summary>
    Task<ApiResult> MarkReadAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><c>getMyNotificationPreferences</c>.</summary>
    Task<ApiResult<NotificationPreferencesModel>> GetPreferencesAsync(CancellationToken cancellationToken = default);

    /// <summary><c>updateMyNotificationPreferences</c>.</summary>
    Task<ApiResult<NotificationPreferencesModel>> SavePreferencesAsync(NotificationPreferencesModel preferences, CancellationToken cancellationToken = default);
}

/// <summary>Adaptateur de <see cref="INotificationApi"/> sur le client d'API généré (Kiota).</summary>
public sealed class NotificationApi : INotificationApi
{
    /// <summary>Nombre de notifications par page.</summary>
    public const int PageSize = 50;

    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public NotificationApi(HealthyApiClient client) => _client = client;

    /// <inheritdoc />
    public Task<ApiResult<NotificationPage>> ListAsync(int page = 1, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () =>
        {
            var result = await _client.Api.V1.Notifications.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.Page = page;
                    configuration.QueryParameters.PageSize = PageSize;
                },
                cancellationToken);
            var items = (result?.Items ?? [])
                .Select(n => new NotificationModel(n.Id ?? Guid.Empty, n.Title ?? string.Empty, n.Body ?? string.Empty, n.AppointmentId, n.WaitlistOfferId, n.OccurredAt, n.ReadAt is not null))
                .ToList();
            return new NotificationPage(items, result?.TotalCount ?? items.Count);
        });

    /// <inheritdoc />
    public async Task<ApiResult> MarkReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await ApiCalls.RunAsync(async () =>
        {
            await _client.Api.V1.Notifications[id].Read.PatchAsync(cancellationToken: cancellationToken);
            return true;
        });
        return result.IsSuccess ? ApiResult.Success() : ApiResult.Failure(result.Problem!);
    }

    /// <inheritdoc />
    public Task<ApiResult<NotificationPreferencesModel>> GetPreferencesAsync(CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.NotificationPreferences.Me.GetAsync(cancellationToken: cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<NotificationPreferencesModel>> SavePreferencesAsync(NotificationPreferencesModel preferences, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.NotificationPreferences.Me.PutAsync(
            new NotificationPreferences { Reminders = preferences.Reminders, Email = preferences.Email }, cancellationToken: cancellationToken)));

    private static NotificationPreferencesModel ToModel(NotificationPreferences? preferences) =>
        new(preferences?.Reminders ?? true, preferences?.Email ?? true);
}
