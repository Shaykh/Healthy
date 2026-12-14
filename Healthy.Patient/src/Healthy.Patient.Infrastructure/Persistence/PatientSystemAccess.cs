using Healthy.Patient.Application.Abstractions;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Implémentation de <see cref="IPatientSystemAccess"/> : l'état est porté par un <see cref="AsyncLocal{T}"/> (isolé par requête, message ou tâche), enregistré en singleton.
/// Rien ne l'ouvre par défaut : <see cref="IsActive"/> vaut <see langword="false"/> hors d'un bloc <see cref="Begin"/>.
/// </summary>
public sealed class PatientSystemAccess : IPatientSystemAccess
{
    private readonly AsyncLocal<PatientSystemReason?> _current = new();

    /// <inheritdoc />
    public bool IsActive => _current.Value is not null;

    /// <summary>Motif de la portée ouverte, ou <see langword="null"/> (journalisation, tests).</summary>
    public PatientSystemReason? Reason => _current.Value;

    /// <inheritdoc />
    public IDisposable Begin(PatientSystemReason reason)
    {
        var previous = _current.Value;
        _current.Value = reason;
        return new Restorer(this, previous);
    }

    private sealed class Restorer(PatientSystemAccess owner, PatientSystemReason? previous) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                owner._current.Value = previous;
        }
    }
}
