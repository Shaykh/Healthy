using Android.App;
using Android.Runtime;

namespace Healthy.Mobile.Pro;

/// <summary>
/// Application Android (Seneya Pro). La configuration de sécurité réseau (trafic en clair vers 10.0.2.2) n'est référencée qu'en Debug : l'APK Release n'autorise
/// aucun trafic en clair (REV-10-013, D14).
/// </summary>
#if DEBUG
[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
[Application]
#endif
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
