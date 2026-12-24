using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Préférences d'un compte patient (<c>notification_preferences</c>, US-045, RG-049) : rappels et e-mails seulement. Les SMS de confirmation, d'annulation, de déplacement et
/// d'offre ne sont pas des préférences. Sous portée patient ; l'identifiant est celui du patient.
/// </summary>
public sealed class NotificationPreference : Entity, IPatientScoped
{
    private NotificationPreference()
    {
    }

    private NotificationPreference(Guid patientId) : base(patientId) => PatientId = patientId;

    /// <summary>Patient.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Rappels par SMS ; lus à l'envoi.</summary>
    public bool Reminders { get; private set; } = true;

    /// <summary>E-mails ; sans effet tant qu'aucun e-mail patient n'existe.</summary>
    public bool Email { get; private set; } = true;

    /// <summary>Préférences par défaut d'un patient.</summary>
    public static NotificationPreference Create(Guid patientId) => new(patientId);

    /// <summary>Enregistre les choix.</summary>
    public void Update(bool reminders, bool email)
    {
        Reminders = reminders;
        Email = email;
        UpdatedAt = DateTime.UtcNow;
    }
}
