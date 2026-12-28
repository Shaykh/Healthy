using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Notifications;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Une notification affichée ; non lue, elle porte aussi un mot (jamais la couleur seule).</summary>
public sealed record NotificationItem(NotificationModel Notification)
{
    /// <summary>Vrai si elle n'est pas lue.</summary>
    public bool IsUnread => !Notification.IsRead;

    /// <summary>Clé du mot d'état.</summary>
    public string StatusKey => IsUnread ? "notifications.unread" : "notifications.read";
}

/// <summary>Écran à ouvrir depuis une notification.</summary>
public sealed record NotificationTarget(Guid? AppointmentId, Guid? OfferId);

/// <summary>Mes notifications (US-045).</summary>
public sealed partial class NotificationsViewModel : PatientScreenViewModel
{
    private readonly INotificationApi _api;
    private readonly IAccessTokenSource _tokens;

    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private bool _isEmpty;

    /// <summary>Crée l'écran.</summary>
    public NotificationsViewModel(INotificationApi api, IAccessTokenSource tokens)
    {
        _api = api;
        _tokens = tokens;
    }

    /// <summary>Notifications, les plus récentes d'abord (ordre du serveur).</summary>
    public ObservableCollection<NotificationItem> Items { get; } = [];

    /// <summary>(Re)charge la liste.</summary>
    public async Task LoadAsync()
    {
        ClearMessages();
        IsEmpty = false;
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            Items.Clear();
            return;
        }

        IsBusy = true;
        try
        {
            var page = await _api.ListAsync();
            Items.Clear();
            if (!page.IsSuccess)
            {
                Fail(page.Problem!);
                return;
            }

            foreach (var notification in page.Value!.Items)
            {
                Items.Add(new NotificationItem(notification));
            }

            IsEmpty = Items.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Marque comme lue.</summary>
    public async Task MarkReadAsync(NotificationItem item)
    {
        var index = Items.IndexOf(item);
        if (index < 0 || !item.IsUnread)
        {
            return;
        }

        ClearMessages();
        var result = await _api.MarkReadAsync(item.Notification.Id);
        if (!result.IsSuccess)
        {
            Fail(result.Problem!);
            return;
        }

        Items[index] = new NotificationItem(item.Notification with { IsRead = true });
    }

    /// <summary>Marque comme lue et indique l'écran à ouvrir, s'il y en a un.</summary>
    public async Task<NotificationTarget?> OpenAsync(NotificationItem item)
    {
        await MarkReadAsync(item);
        var notification = item.Notification;
        return notification.AppointmentId is null && notification.WaitlistOfferId is null
            ? null
            : new NotificationTarget(notification.AppointmentId, notification.WaitlistOfferId);
    }
}

/// <summary>Préférences de notification (US-046) : les SMS obligatoires ne sont pas un réglage (RG-049).</summary>
public sealed partial class NotificationPreferencesViewModel : PatientScreenViewModel
{
    private readonly INotificationApi _api;
    private readonly IAccessTokenSource _tokens;

    [ObservableProperty] private bool _reminders;
    [ObservableProperty] private bool _email;
    [ObservableProperty] private bool _canSave;
    [ObservableProperty] private bool _isSignedOut;

    /// <summary>Crée l'écran.</summary>
    public NotificationPreferencesViewModel(INotificationApi api, IAccessTokenSource tokens)
    {
        _api = api;
        _tokens = tokens;
    }

    /// <summary>Charge les préférences : sans elles, rien ne peut être enregistré.</summary>
    public async Task LoadAsync()
    {
        ClearMessages();
        CanSave = false;
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            return;
        }

        var result = await _api.GetPreferencesAsync();
        if (!result.IsSuccess)
        {
            Fail(result.Problem!);
            return;
        }

        Reminders = result.Value!.Reminders;
        Email = result.Value.Email;
        CanSave = true;
    }

    /// <summary>Enregistre.</summary>
    public async Task SaveAsync()
    {
        if (!CanSave || IsBusy)
        {
            return;
        }

        ClearMessages();
        IsBusy = true;
        try
        {
            var result = await _api.SavePreferencesAsync(new NotificationPreferencesModel(Reminders, Email));
            if (result.IsSuccess)
            {
                Succeed("preferences.saved");
            }
            else
            {
                Fail(result.Problem!);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
