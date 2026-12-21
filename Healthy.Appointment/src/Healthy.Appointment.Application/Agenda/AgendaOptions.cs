namespace Healthy.Appointment.Application.Agenda;

/// <summary>Options de l'agenda (section de configuration <c>Agenda</c>).</summary>
public sealed class AgendaOptions
{
    /// <summary>Fuseau horaire local des plages et des créneaux (RG-048) ; défaut <c>Africa/Abidjan</c>.</summary>
    public string TimeZone { get; set; } = "Africa/Abidjan";
}
