using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Payments;

namespace Healthy.Mobile.Patient.Services;

/// <summary>Stockage clé-valeur de l'appareil sur les préférences MAUI (cache « hors connexion » de l'annuaire : fiches publiques seulement).</summary>
internal sealed class PreferencesKeyValueStore : IKeyValueStore
{
    /// <inheritdoc />
    public string? Get(string key) => Preferences.Default.Get<string?>(key, null);

    /// <inheritdoc />
    public void Set(string key, string value) => Preferences.Default.Set(key, value);

    /// <inheritdoc />
    public void Remove(string key) => Preferences.Default.Remove(key);
}

/// <summary>Paramètre « données réduites » de l'application, mémorisé dans les préférences (désactivé par défaut).</summary>
internal sealed class PreferencesDataSavingSettings : IDataSavingSettings
{
    private const string Key = "data_saving.reduced";

    /// <inheritdoc />
    public bool ReducedData
    {
        get => Preferences.Default.Get(Key, false);
        set => Preferences.Default.Set(Key, value);
    }
}

/// <summary>Position de l'appareil : l'autorisation est demandée à l'usage (US-021), un refus ou une position indisponible donne <see langword="null"/>.</summary>
internal sealed class DeviceLocationProvider : ILocationProvider
{
    /// <inheritdoc />
    public async Task<GeoPosition?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (status != PermissionStatus.Granted)
            {
                return null;
            }

            var location = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)), cancellationToken);
            return location is null ? null : new GeoPosition(location.Latitude, location.Longitude);
        }
        catch (Exception exception) when (exception is FeatureNotSupportedException or FeatureNotEnabledException or PermissionException)
        {
            return null;
        }
    }
}

/// <summary>Actions natives : application de cartes (<c>Map.OpenAsync</c>), partage natif (WhatsApp, SMS) et presse-papiers (D11).</summary>
internal sealed class DeviceNativeActions : INativeActions
{
    /// <inheritdoc />
    public Task OpenMapAsync(GeoPosition position, string label) =>
        Map.Default.OpenAsync(position.Latitude, position.Longitude, new MapLaunchOptions { Name = label });

    /// <inheritdoc />
    public Task ShareAsync(string title, string url) =>
        Share.Default.RequestAsync(new ShareTextRequest { Title = title, Subject = title, Text = $"{title}\n{url}", Uri = url });

    /// <inheritdoc />
    public Task CopyAsync(string text) => Clipboard.Default.SetTextAsync(text);
}

/// <summary>
/// Fichier de calendrier (US-038) : écrit dans le cache de l'application puis remis à l'application de calendrier, à défaut au partage natif.
/// Effacé avec la session.
/// </summary>
internal sealed class CalendarFilePublisher : ICalendarPublisher
{
    private const string ContentType = "text/calendar";

    private static string PathOf(string fileName) => Path.Combine(FileSystem.CacheDirectory, fileName);

    /// <inheritdoc />
    public async Task PublishAsync(string fileName, string content)
    {
        var path = PathOf(fileName);
        await File.WriteAllTextAsync(path, content);
        var file = new ReadOnlyFile(path, ContentType);
        if (!await Launcher.Default.OpenAsync(new OpenFileRequest(fileName, file)))
        {
            await Share.Default.RequestAsync(new ShareFileRequest(fileName, new ShareFile(path, ContentType)));
        }
    }

    /// <inheritdoc />
    public void Clear() => File.Delete(PathOf(ICalendarFile.FileName));
}

/// <summary>Navigateur du système (jamais une vue intégrée) pour la page de paiement de l'agrégateur (D17).</summary>
internal sealed class DeviceBrowser : IExternalBrowser
{
    /// <inheritdoc />
    public Task OpenAsync(Uri address) => Browser.Default.OpenAsync(address, BrowserLaunchMode.External);
}
