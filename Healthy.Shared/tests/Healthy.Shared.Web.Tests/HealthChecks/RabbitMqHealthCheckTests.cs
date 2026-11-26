using System.Diagnostics;
using Healthy.Shared.HealthChecks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Shouldly;

namespace Healthy.Shared.Web.Tests.HealthChecks;

/// <summary>
/// Itération 06, Task 3 (7.1) : la sonde RabbitMQ crée sa connexion elle-même, de façon asynchrone et bornée par un délai de 5 s ;
/// l'application démarre et <c>/health</c> répond <c>Degraded</c> quand le courtier est arrêté.
/// </summary>
/// <remarks>
/// Niveau choisi : hôte Kestrel réel sur une adresse de boucle locale (sans package de test supplémentaire). Le courtier est
/// simulé par un port fermé et PostgreSQL n'est pas sollicité : le point d'accès de test n'évalue que la sonde « rabbitmq ».
/// </remarks>
public sealed class RabbitMqHealthCheckTests
{
    private const string UnreachableBroker = "amqp://guest:guest@127.0.0.1:1/";

    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1",
            ["ConnectionStrings:RabbitMQ"] = UnreachableBroker
        })
        .Build();

    [Fact]
    public void Given_RabbitMqConfigured_When_AddingHealthChecks_Then_NoSynchronousConnectionSingletonAndProbeHasFiveSecondTimeout()
    {
        var services = new ServiceCollection();

        services.AddApiHealthChecks(CreateConfiguration());

        services.Any(d => d.ServiceType == typeof(IConnection)).ShouldBeFalse("the probe creates its own connection asynchronously");
        using var provider = services.BuildServiceProvider();
        var registration = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations.Single(r => r.Name == "rabbitmq");
        registration.Timeout.ShouldBe(TimeSpan.FromSeconds(5));
        registration.FailureStatus.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public async Task Given_BrokerStopped_When_ApplicationStartsAndHealthIsRequested_Then_RespondsDegradedWithinProbeTimeout()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddConfiguration(CreateConfiguration());
        builder.Services.AddApiHealthChecks(builder.Configuration);
        await using var app = builder.Build();
        app.MapHealthChecks("/health/rabbitmq", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("rabbitmq"),
            ResponseWriter = async (context, report) => await context.Response.WriteAsync(report.Status.ToString())
        });

        await app.StartAsync();
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) };
            var stopwatch = Stopwatch.StartNew();

            var response = await client.GetAsync("/health/rabbitmq");

            stopwatch.Stop();
            (await response.Content.ReadAsStringAsync()).ShouldBe("Degraded");
            stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5), "the probe must answer within its timeout");
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
