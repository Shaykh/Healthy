using Android.App;
using Android.Content;
using Android.Content.PM;
using Microsoft.Maui.Authentication;

namespace Healthy.Mobile.Pro;

/// <summary>Reçoit la redirection <c>ci.healthy.seneya.pro://callback</c> de Keycloak et la rend à <see cref="WebAuthenticator"/>.</summary>
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "ci.healthy.seneya.pro",
    DataHost = "callback")]
public class WebAuthenticationCallbackActivity : WebAuthenticatorCallbackActivity
{
}
