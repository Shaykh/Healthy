namespace Healthy.Mobile.Core.Authentication;

/// <summary>Stockage sécurisé de la session (Keystore Android, Keychain iOS) ; implémenté par l'application, hors de Core.</summary>
public interface ISecureTokenStore
{
    /// <summary>Session mémorisée, ou <see langword="null"/> si aucune (ou illisible).</summary>
    Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Remplace la session mémorisée.</summary>
    Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default);

    /// <summary>Efface la session mémorisée.</summary>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
