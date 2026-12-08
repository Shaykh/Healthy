namespace Healthy.Mobile.Core.Authentication;

/// <summary>Issue de la demande de déverrouillage à l'appareil.</summary>
public enum UnlockOutcome
{
    /// <summary>Biométrie ou code de l'appareil accepté.</summary>
    Succeeded,

    /// <summary>Refusé ou annulé par l'utilisateur.</summary>
    Denied,

    /// <summary>L'appareil n'a ni biométrie enregistrée ni verrouillage d'écran.</summary>
    NotAvailable,
}

/// <summary>Déverrouillage par la biométrie ou le code de l'appareil ; implémenté par l'application (D12).</summary>
public interface IDeviceUnlock
{
    /// <summary>Demande à l'utilisateur de s'authentifier auprès de l'appareil.</summary>
    Task<UnlockOutcome> AuthenticateAsync(CancellationToken cancellationToken = default);
}
