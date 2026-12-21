using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// État transverse d'un professionnel (table <c>professional_states</c>, décision de l'utilisateur du 21/12/2026, écart à D4) : suspension (<c>staff.professional-suspended</c>)
/// et nom affiché (<c>staff.professional-profile-changed</c>). Ces deux événements n'ont pas d'établissement : la table est <b>hors RLS</b> (exception figée par un test
/// d'architecture), ne contient que l'identifiant, un drapeau et un nom public, et n'est lue qu'en interne (validation des plages, agenda), jamais exposée telle quelle.
/// L'identifiant est celui du professionnel.
/// </summary>
public sealed class ProfessionalState : Entity
{
    private ProfessionalState()
    {
    }

    /// <summary>Nom affiché, ou <see langword="null"/> s'il n'est pas encore reçu.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>Professionnel suspendu.</summary>
    public bool Suspended { get; private set; }

    /// <summary>Fin prévue de la suspension, ou <see langword="null"/> si elle n'a pas de terme.</summary>
    public DateTime? SuspendedUntil { get; private set; }

    /// <summary>Date (UTC) du dernier événement de suspension appliqué.</summary>
    public DateTime SuspensionEventAt { get; private set; }

    /// <summary>Date (UTC) du dernier événement de profil appliqué.</summary>
    public DateTime ProfileEventAt { get; private set; }

    /// <summary>Crée l'état d'un professionnel (neutre).</summary>
    public static ProfessionalState Create(Guid professionalId) => new() { Id = professionalId };

    /// <summary>Le professionnel est suspendu à l'instant donné (la suspension sans terme dure jusqu'à nouvel ordre).</summary>
    public bool IsSuspendedAt(DateTime nowUtc) => Suspended && (SuspendedUntil is null || SuspendedUntil > nowUtc);

    /// <summary>Applique une suspension ; un événement plus ancien que le dernier appliqué est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool ApplySuspension(DateTime? until, DateTime occurredAt)
    {
        if (SuspensionEventAt != default && occurredAt < SuspensionEventAt)
            return false;

        Suspended = true;
        SuspendedUntil = until;
        SuspensionEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>Applique le nom affiché ; un événement plus ancien que le dernier appliqué est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool ApplyProfile(string displayName, DateTime occurredAt)
    {
        if (ProfileEventAt != default && occurredAt < ProfileEventAt)
            return false;

        DisplayName = displayName;
        ProfileEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
