namespace Healthy.Mobile.Core.Agenda;

/// <summary>Rôle de couleur de la charte (<c>--hy-color-*</c>, <c>Hy…</c> en XAML) d'une ligne d'agenda : jamais une couleur en dur.</summary>
public enum AgendaRole
{
    /// <summary>Plage de disponibilité (rôle <c>Primary</c>).</summary>
    Primary,

    /// <summary>Neutre : plage non réservable en ligne, rendez-vous expiré (rôle <c>Surface</c>).</summary>
    Neutral,

    /// <summary>Confirmé, terminé (rôle <c>Success</c>).</summary>
    Success,

    /// <summary>En attente (rôle <c>Warning</c>).</summary>
    Warning,

    /// <summary>Arrivé, en consultation (rôle <c>Info</c>).</summary>
    Info,

    /// <summary>Annulé, absent (rôle <c>Danger</c>).</summary>
    Danger,
}

/// <summary>Présentation d'une ligne : rôle de couleur, icône (Material Symbols) et clé du mot affiché ; le statut ne repose jamais sur la couleur seule (AGE-014).</summary>
/// <param name="Role">Rôle de couleur.</param>
/// <param name="Glyph">Glyphe Material Symbols Rounded.</param>
/// <param name="LabelKey">Clé de ressource du mot (« Confirmé », « Bloqué »…).</param>
/// <param name="Dashed">Vrai pour un blocage (bordure en pointillés).</param>
public sealed record AgendaItemStyle(AgendaRole Role, string Glyph, string LabelKey, bool Dashed);

/// <summary>Associe une ligne d'agenda à sa présentation (couleur, icône, mot, pointillés).</summary>
public static class AgendaItemStyles
{
    /// <summary>Présentation de la ligne.</summary>
    public static AgendaItemStyle For(AgendaItem item) => item.Kind switch
    {
        AgendaItemKind.Block => new AgendaItemStyle(AgendaRole.Neutral, "\ue14b", "agenda.block", true),
        AgendaItemKind.Availability => item.OnlineBooking
            ? new AgendaItemStyle(AgendaRole.Primary, "\ue614", "agenda.availability_online", false)
            : new AgendaItemStyle(AgendaRole.Neutral, "\ue8b5", "agenda.availability_offline", false),
        _ => ForStatus(item.Status),
    };

    private static AgendaItemStyle ForStatus(string? status) => status switch
    {
        "confirmed" => new AgendaItemStyle(AgendaRole.Success, "\ue86c", "agenda.status.confirmed", false),
        "completed" => new AgendaItemStyle(AgendaRole.Success, "\ue876", "agenda.status.completed", false),
        "pending" => new AgendaItemStyle(AgendaRole.Warning, "\ue88b", "agenda.status.pending", false),
        "pending_payment" => new AgendaItemStyle(AgendaRole.Warning, "\ue8a1", "agenda.status.pending_payment", false),
        "arrived" => new AgendaItemStyle(AgendaRole.Info, "\ue174", "agenda.status.arrived", false),
        "in_consultation" => new AgendaItemStyle(AgendaRole.Info, "\uf109", "agenda.status.in_consultation", false),
        "cancelled" => new AgendaItemStyle(AgendaRole.Danger, "\ue5c9", "agenda.status.cancelled", false),
        "no_show" => new AgendaItemStyle(AgendaRole.Danger, "\ue160", "agenda.status.no_show", false),
        "expired" => new AgendaItemStyle(AgendaRole.Neutral, "\ue889", "agenda.status.expired", false),
        _ => new AgendaItemStyle(AgendaRole.Neutral, "\ue878", "agenda.appointment", false),
    };
}
