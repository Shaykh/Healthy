using System.Net;
using System.Text;

namespace Healthy.Mobile.Core.Tests;

/// <summary>Gestionnaire HTTP de test : renvoie une réponse fixe et garde la dernière requête reçue.</summary>
internal sealed class StubHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _status;
    private readonly string _body;
    private readonly string _mediaType;

    public StubHandler(HttpStatusCode status = HttpStatusCode.OK, string body = "{}", string mediaType = "application/json")
    {
        _status = status;
        _body = body;
        _mediaType = mediaType;
    }

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        var response = new HttpResponseMessage(_status)
        {
            Content = new StringContent(_body, Encoding.UTF8, _mediaType),
            RequestMessage = request,
        };
        return Task.FromResult(response);
    }
}
