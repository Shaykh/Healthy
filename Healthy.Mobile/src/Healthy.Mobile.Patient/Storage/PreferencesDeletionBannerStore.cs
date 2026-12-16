using System.Globalization;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Patient.Storage;

/// <summary>Mémorise dans les préférences la dernière date d'annulation de suppression montrée (préférence d'interface : aucune donnée de santé).</summary>
internal sealed class PreferencesDeletionBannerStore : IDeletionBannerStore
{
    private const string Key = "deletion-cancelled-shown-at";

    public DateTimeOffset? LastShownCancelledAt =>
        DateTimeOffset.TryParse(Preferences.Default.Get<string?>(Key, null), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value) ? value : null;

    public void MarkShown(DateTimeOffset cancelledAt) =>
        Preferences.Default.Set(Key, cancelledAt.ToString("O", CultureInfo.InvariantCulture));
}
