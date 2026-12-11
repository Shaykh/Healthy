using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>
/// Valeurs par défaut et bornes des paramètres d'établissement (chapeau § 5, RG-082). Constantes jusqu'à US-083 (itération 19), qui les rendra
/// paramétrables par la plateforme (D11).
/// </summary>
public static class EstablishmentSettingsBounds
{
    /// <summary>Horizon de réservation par défaut (jours).</summary>
    public const int DefaultBookingHorizonDays = 60;
    /// <summary>Horizon de réservation minimal (jours).</summary>
    public const int MinBookingHorizonDays = 7;
    /// <summary>Horizon de réservation maximal (jours).</summary>
    public const int MaxBookingHorizonDays = 180;

    /// <summary>Délai minimal avant un rendez-vous par défaut (heures).</summary>
    public const int DefaultMinimumNoticeHours = 2;
    /// <summary>Délai minimal avant un rendez-vous maximal (heures).</summary>
    public const int MaxMinimumNoticeHours = 72;

    /// <summary>Délai d'annulation gratuite par défaut (heures).</summary>
    public const int DefaultFreeCancellationHours = 24;
    /// <summary>Délai d'annulation gratuite maximal (heures) ; 100 heures sont refusées (US-019 critère 1).</summary>
    public const int MaxFreeCancellationHours = 72;

    /// <summary>Paiement sur place autorisé par défaut.</summary>
    public const bool DefaultOnSitePaymentAllowed = true;

    /// <summary>Acompte en ligne par défaut (pourcentage du tarif).</summary>
    public const int DefaultDepositPercent = 0;
    /// <summary>Acompte en ligne maximal (pourcentage du tarif).</summary>
    public const int MaxDepositPercent = 100;

    /// <summary>
    /// Rappels par défaut (RG-039, chapeau § 5) : la veille à 18 h (<c>D-1@18:00</c>, heure locale de l'établissement) et 2 heures avant le rendez-vous (<c>PT2H</c>).
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultReminders = ["D-1@18:00", "PT2H"];

    /// <summary>
    /// Format d'un rappel : une durée avant le rendez-vous (<c>PT&lt;n&gt;H</c> ou <c>PT&lt;n&gt;M</c>, 1 à 999) ou <c>D-1@HH:MM</c>, la veille à l'heure locale de
    /// l'établissement (fuseau <c>Africa/Abidjan</c>). Identique au <c>pattern</c> de <c>EstablishmentSettings.reminders</c> dans <c>openapi.yaml</c>.
    /// </summary>
    public const string ReminderPattern = "^(PT[1-9][0-9]{0,2}[HM]|D-1@([01][0-9]|2[0-3]):[0-5][0-9])$";

    /// <summary>Nombre maximal de rappels.</summary>
    public const int MaxReminders = 5;

}

/// <summary>
/// Une version des paramètres d'un établissement (RG-083, D11) : chaque modification crée une version dont <see cref="EffectiveFrom"/> est l'instant
/// d'enregistrement ; la version en vigueur est la plus récente. La non-rétroactivité est appliquée par Appointment, qui fige les paramètres à la réservation.
/// </summary>
public sealed class EstablishmentSettings : Entity, IEstablishmentScoped
{
    private EstablishmentSettings()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Numéro de version (1 à la création de l'établissement).</summary>
    public int Version { get; private set; }

    /// <summary>Horizon de réservation (jours).</summary>
    public int BookingHorizonDays { get; private set; }

    /// <summary>Délai minimal avant un rendez-vous (heures).</summary>
    public int MinimumNoticeHours { get; private set; }

    /// <summary>Délai d'annulation gratuite (heures).</summary>
    public int FreeCancellationHours { get; private set; }

    /// <summary>Paiement sur place autorisé.</summary>
    public bool OnSitePaymentAllowed { get; private set; }

    /// <summary>Acompte en ligne (pourcentage du tarif).</summary>
    public int DepositPercent { get; private set; }

    /// <summary>Rappels (durées ISO 8601 avant le rendez-vous).</summary>
    public IReadOnlyList<string> Reminders { get; private set; } = [];

    /// <summary>Instant d'enregistrement de la version (UTC).</summary>
    public DateTime EffectiveFrom { get; private set; }

    /// <summary>Identifiant Keycloak de l'auteur, ou <see langword="null"/> pour la version initiale.</summary>
    public string? ChangedBy { get; private set; }

    /// <summary>Version initiale, aux valeurs par défaut (créée avec l'établissement).</summary>
    public static EstablishmentSettings CreateDefault(Guid establishmentId, DateTime now) => new()
    {
        EstablishmentId = establishmentId,
        Version = 1,
        BookingHorizonDays = EstablishmentSettingsBounds.DefaultBookingHorizonDays,
        MinimumNoticeHours = EstablishmentSettingsBounds.DefaultMinimumNoticeHours,
        FreeCancellationHours = EstablishmentSettingsBounds.DefaultFreeCancellationHours,
        OnSitePaymentAllowed = EstablishmentSettingsBounds.DefaultOnSitePaymentAllowed,
        DepositPercent = EstablishmentSettingsBounds.DefaultDepositPercent,
        Reminders = EstablishmentSettingsBounds.DefaultReminders,
        EffectiveFrom = now
    };

    /// <summary>
    /// Crée la version suivante après contrôle des bornes (<see cref="EstablishmentSettingsBounds"/>) ; une valeur hors bornes renvoie
    /// <c>directory.setting_out_of_bounds</c>.
    /// </summary>
    public static Result<EstablishmentSettings> CreateNext(
        EstablishmentSettings current, int bookingHorizonDays, int minimumNoticeHours, int freeCancellationHours, bool onSitePaymentAllowed,
        int depositPercent, IReadOnlyList<string> reminders, string? changedBy, DateTime now)
    {
        if (bookingHorizonDays is < EstablishmentSettingsBounds.MinBookingHorizonDays or > EstablishmentSettingsBounds.MaxBookingHorizonDays)
            return Failure("bookingHorizonDays", $"{EstablishmentSettingsBounds.MinBookingHorizonDays} to {EstablishmentSettingsBounds.MaxBookingHorizonDays} days");
        if (minimumNoticeHours is < 0 or > EstablishmentSettingsBounds.MaxMinimumNoticeHours)
            return Failure("minimumNoticeHours", $"0 to {EstablishmentSettingsBounds.MaxMinimumNoticeHours} hours");
        if (freeCancellationHours is < 0 or > EstablishmentSettingsBounds.MaxFreeCancellationHours)
            return Failure("freeCancellationHours", $"0 to {EstablishmentSettingsBounds.MaxFreeCancellationHours} hours");
        if (depositPercent is < 0 or > EstablishmentSettingsBounds.MaxDepositPercent)
            return Failure("depositPercent", $"0 to {EstablishmentSettingsBounds.MaxDepositPercent} percent");
        if (!AreValidReminders(reminders))
            return Failure("reminders", $"at most {EstablishmentSettingsBounds.MaxReminders} reminders, each 'PT<n>H', 'PT<n>M' or 'D-1@HH:MM'");

        return Result.Success(new EstablishmentSettings
        {
            EstablishmentId = current.EstablishmentId,
            Version = current.Version + 1,
            BookingHorizonDays = bookingHorizonDays,
            MinimumNoticeHours = minimumNoticeHours,
            FreeCancellationHours = freeCancellationHours,
            OnSitePaymentAllowed = onSitePaymentAllowed,
            DepositPercent = depositPercent,
            Reminders = reminders.ToList(),
            EffectiveFrom = now,
            ChangedBy = changedBy
        });
    }

    private static Result<EstablishmentSettings> Failure(string setting, string bounds) =>
        Result.Failure<EstablishmentSettings>(DirectoryErrors.SettingOutOfBounds(setting, bounds));

    private static bool AreValidReminders(IReadOnlyList<string> reminders)
    {
        if (reminders.Count > EstablishmentSettingsBounds.MaxReminders)
            return false;

        foreach (var reminder in reminders)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(reminder, EstablishmentSettingsBounds.ReminderPattern, System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                return false;
        }

        return true;
    }
}
