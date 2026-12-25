using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>Version des <c>reminders</c> d'un établissement (<c>directory.establishment-settings-changed</c>, RG-083), sous RLS d'établissement.</summary>
public sealed class ReminderSettings : Entity, IEstablishmentScoped
{
    private ReminderSettings()
    {
    }

    /// <summary>Établissement.</summary>
    public Guid EstablishmentId { get; private set; }

    /// <summary>Numéro de la version.</summary>
    public int Version { get; private set; }

    /// <summary>Rappels de la version.</summary>
    public List<string> Reminders { get; private set; } = [];

    /// <summary>Date (UTC) d'effet de la version.</summary>
    public DateTime EffectiveFrom { get; private set; }

    /// <summary>Crée la projection d'une version.</summary>
    public static ReminderSettings Create(Guid establishmentId, int version, IReadOnlyList<string> reminders, DateTime effectiveFrom) =>
        new() { EstablishmentId = establishmentId, Version = version, Reminders = [.. reminders], EffectiveFrom = effectiveFrom };
}
