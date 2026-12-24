namespace Healthy.Mobile.Core.Agenda;

/// <summary>Nature d'une ligne de l'agenda.</summary>
public enum AgendaItemKind
{
    /// <summary>Plage de disponibilité.</summary>
    Availability,

    /// <summary>Rendez-vous.</summary>
    Appointment,

    /// <summary>Blocage (affiché en pointillés).</summary>
    Block,
}

/// <summary>Vue de l'agenda de Seneya Pro (lecture seule) : jour ou semaine.</summary>
public enum AgendaView
{
    /// <summary>Un jour.</summary>
    Day,

    /// <summary>Une semaine, du lundi au dimanche.</summary>
    Week,
}

/// <summary>Ligne de l'agenda : plage (<see cref="OnlineBooking"/>), blocage (<see cref="Label"/> : motif) ou rendez-vous (<see cref="Status"/> : statut du contrat, <see cref="Label"/> : acte, <see cref="Code"/> ; jamais le
/// nom du patient, D9).</summary>
public sealed record AgendaItem(AgendaItemKind Kind, DateTimeOffset Start, DateTimeOffset End, Guid? SiteId, bool OnlineBooking, string? Status, string? Label, string? Code = null)
{
    /// <summary>Plage horaire affichée (<c>HH:mm - HH:mm</c>, heure d'Abidjan).</summary>
    public string TimeRange =>
        $"{Appointments.AbidjanTime.ToLocal(Start).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)} - {Appointments.AbidjanTime.ToLocal(End).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}";
}

/// <summary>Agenda lu : établissement, praticien, fenêtre et lignes.</summary>
public sealed record AgendaSnapshot(Guid EstablishmentId, Guid ProfessionalId, DateTimeOffset From, DateTimeOffset To, IReadOnlyList<AgendaItem> Items);

/// <summary>Agenda gardé sur l'appareil et la date de sa lecture (« Données du &lt;date&gt;»).</summary>
public sealed record CachedAgenda(AgendaSnapshot Snapshot, DateTimeOffset SavedAt);

/// <summary>Un jour de l'agenda (heure d'Abidjan), lignes triées par début.</summary>
public sealed record AgendaDayModel(DateOnly Date, IReadOnlyList<AgendaItem> Items)
{
    /// <summary>Jour lisible dans la langue de l'application (« mardi 22 décembre »).</summary>
    public string DayLabel => Date.ToString("dddd d MMMM", System.Globalization.CultureInfo.CurrentUICulture);
}
