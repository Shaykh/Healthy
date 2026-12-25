using Healthy.Appointment.Application.Booking;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Implémentation de <see cref="IAppointmentSystemAccess"/> : l'état est porté par un <see cref="AsyncLocal{T}"/> (isolé par requête, message ou tâche), enregistré en singleton.
/// Rien ne l'ouvre par défaut : <see cref="IsActive"/> vaut <see langword="false"/> hors d'un bloc <see cref="Begin"/>.
/// </summary>
public sealed class AppointmentSystemAccess : IAppointmentSystemAccess
{
    private readonly AsyncLocal<AppointmentSystemReason?> _current = new();

    /// <summary>Une portée système est ouverte.</summary>
    public bool IsActive => _current.Value is not null;

    /// <summary>Motif de la portée ouverte, ou <see langword="null"/>.</summary>
    public AppointmentSystemReason? Reason => _current.Value;

    /// <inheritdoc />
    public IDisposable Begin(AppointmentSystemReason reason)
    {
        var previous = _current.Value;
        _current.Value = reason;
        return new Restorer(this, previous);
    }

    private sealed class Restorer(AppointmentSystemAccess owner, AppointmentSystemReason? previous) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                owner._current.Value = previous;
        }
    }
}
