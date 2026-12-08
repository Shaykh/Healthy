using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Localization;
using Plugin.Maui.Biometric;

namespace Healthy.Mobile.Patient.Authentication;

/// <summary>Déverrouillage par la biométrie ou, à défaut, le code de l'appareil (<c>Plugin.Maui.Biometric</c>, MIT).</summary>
internal sealed class BiometricDeviceUnlock : IDeviceUnlock
{
    private readonly Localizer _localizer;

    public BiometricDeviceUnlock(Localizer localizer)
    {
        _localizer = localizer;
    }

    public async Task<UnlockOutcome> AuthenticateAsync(CancellationToken cancellationToken = default)
    {
#if ANDROID
        // Ni biométrie enregistrée ni verrouillage d'écran : rien à demander, la connexion par OTP est la seule voie.
        if (Platform.AppContext.GetSystemService(Android.Content.Context.KeyguardService) is Android.App.KeyguardManager { IsDeviceSecure: false })
        {
            return UnlockOutcome.NotAvailable;
        }
#endif
        var request = new AuthenticationRequest
        {
            Title = _localizer.Get("account.unlock.prompt.title"),
            Description = _localizer.Get("account.unlock.prompt.description"),
            NegativeText = _localizer.Get("account.unlock.prompt.cancel"),
            AllowPasswordAuth = true,
            AuthStrength = AuthenticatorStrength.Weak,
        };

        var response = await BiometricAuthenticationService.Default.AuthenticateAsync(request, cancellationToken);
        return response.Status == BiometricResponseStatus.Success ? UnlockOutcome.Succeeded : UnlockOutcome.Denied;
    }
}
