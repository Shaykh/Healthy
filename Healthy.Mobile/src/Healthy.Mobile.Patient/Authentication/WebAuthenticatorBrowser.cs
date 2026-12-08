using Duende.IdentityModel.Client;
using Duende.IdentityModel.OidcClient.Browser;

namespace Healthy.Mobile.Patient.Authentication;

/// <summary>Navigateur du client OIDC : onglet personnalisé Chrome (Android) ou <c>ASWebAuthenticationSession</c> (iOS) par <see cref="WebAuthenticator"/>.</summary>
internal sealed class WebAuthenticatorBrowser : Duende.IdentityModel.OidcClient.Browser.IBrowser
{
    public async Task<BrowserResult> InvokeAsync(BrowserOptions options, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await WebAuthenticator.Default.AuthenticateAsync(new Uri(options.StartUrl), new Uri(options.EndUrl));
            var response = new RequestUrl(options.EndUrl).Create(new Parameters(result.Properties));
            return new BrowserResult { Response = response, ResultType = BrowserResultType.Success };
        }
        catch (TaskCanceledException)
        {
            return new BrowserResult { ResultType = BrowserResultType.UserCancel, Error = "The user closed the browser." };
        }
    }
}
