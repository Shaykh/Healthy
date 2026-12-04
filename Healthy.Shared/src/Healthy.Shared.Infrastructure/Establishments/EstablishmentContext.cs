using Healthy.Shared.Application.Establishments;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>
/// Implémentation du contexte d'établissement : la valeur courante est portée par un <see cref="AsyncLocal{T}"/>, donc isolée par flux d'exécution
/// asynchrone (une requête, un message consommé) même si l'instance est partagée (enregistrée en singleton).
/// </summary>
public sealed class EstablishmentContext : IEstablishmentContext, IEstablishmentContextAccessor
{
    private readonly AsyncLocal<Scope?> _current = new();

    /// <inheritdoc />
    public Guid? EstablishmentId => _current.Value?.EstablishmentId;

    /// <inheritdoc />
    public Guid? PatientId => _current.Value?.PatientId;

    /// <inheritdoc />
    public IDisposable Use(Guid? establishmentId, Guid? patientId = null)
    {
        var previous = _current.Value;
        _current.Value = new Scope(establishmentId, patientId);
        return new Restorer(this, previous);
    }

    private sealed record Scope(Guid? EstablishmentId, Guid? PatientId);

    private sealed class Restorer(EstablishmentContext owner, Scope? previous) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                owner._current.Value = previous;
        }
    }
}
