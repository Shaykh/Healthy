using System.Net;
using System.Text;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Gestionnaire HTTP de test : répond par une fonction et garde les requêtes avec leur corps.</summary>
internal sealed class RecordingHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        // Le client Kiota compresse éventuellement : le corps est lu tel quel (aucun gestionnaire de compression dans ces tests).
        Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        return _respond(request);
    }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    public static HttpResponseMessage Problem(HttpStatusCode status, string code, string extra = "") =>
        Json($$"""{"status":{{(int)status}},"code":"{{code}}"{{extra}}}""", status, "application/problem+json");

    public HealthyApiClient Client() => HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, this);
}
