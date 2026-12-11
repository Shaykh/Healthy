using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Middleware;

/// <summary>
/// REV-12-001 : le jeton d'invitation (chemin) et l'adresse e-mail cherchée par le support (requête) ne doivent jamais figurer dans les journaux de
/// la Gateway. YARP écrit l'URL complète de destination au niveau <c>Information</c> pour chaque requête relayée ; la catégorie du transfert est relevée.
/// </summary>
public class SensitiveLoggingTests
{
    private const string Token = "11111111-2222-3333-4444-555555555555.SECRETTOKEN";
    private const string Email = "a@b.ci";

    private sealed class CaptureProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CaptureLogger(this);

        public void Dispose()
        {
        }

        private sealed class CaptureLogger(CaptureProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (owner.Messages)
                    owner.Messages.Add(formatter(state, exception));
            }
        }
    }

    [Fact]
    public async Task Given_InvitationTokenAndSupportEmail_When_Proxying_Then_NoGatewayLogContainsThem()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var backend = builder.Build();
        backend.MapGet("/api/v1/invitations/{token}", () => Results.Ok());
        backend.MapGet("/api/v1/support/professionals", () => Results.Ok());
        await backend.StartAsync();
        await using var _ = backend;
        var address = backend.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        var capture = new CaptureProvider();
        await using var gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Development");
            host.UseSetting("RateLimiting:Disabled", "true");
            host.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            host.UseSetting("ReverseProxy:Clusters:staff-api:Destinations:default:Address", address);
            host.ConfigureLogging(logging => logging.AddProvider(capture));
        });
        using var client = gateway.CreateClient();

        var invitation = await client.GetAsync($"/api/v1/invitations/{Token}");
        var support = await client.GetAsync($"/api/v1/support/professionals?email={Uri.EscapeDataString(Email)}");

        invitation.IsSuccessStatusCode.ShouldBeTrue();
        support.IsSuccessStatusCode.ShouldBeTrue();
        List<string> messages;
        lock (capture.Messages)
            messages = [.. capture.Messages];
        messages.ShouldNotBeEmpty();
        messages.ShouldAllBe(message => !message.Contains("SECRETTOKEN") && !message.Contains(Email) && !message.Contains("a%40b.ci"));
    }
}
