namespace Healthy.Notification.Application.Appointments;

/// <summary>Configuration des SMS de rendez-vous (section <c>Notification</c>).</summary>
public sealed class AppointmentNotificationOptions
{
    /// <summary>Base d'URL du web patient pour le lien d'une offre (<c>Notification:PatientWebBaseUrl</c>).</summary>
    public string PatientWebBaseUrl { get; set; } = "http://localhost:4201";

    /// <summary>Fuseau des heures affichées (<c>Notification:TimeZone</c>, RG-048).</summary>
    public string TimeZone { get; set; } = "Africa/Abidjan";

    /// <summary>Attentes entre deux essais d'envoi : trois essais au total (<c>Notification:Delivery:RetryDelays</c>).</summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; set; } = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    /// <summary>Durée du bail d'un envoi, prolongé avant chaque envoi du lot ; l'appel au fournisseur est interrompu à la moitié.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Envois traités au plus par passe.</summary>
    public int BatchSize { get; set; } = 50;
}
