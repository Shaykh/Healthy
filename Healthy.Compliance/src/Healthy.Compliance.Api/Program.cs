using Healthy.Compliance.Application;
using Healthy.Compliance.Application.Commands.RepublishConsents;
using Healthy.Compliance.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Compliance API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
// Commande de rattrapage (itération 16) : `dotnet Healthy.Compliance.Api.dll republish-consents` écrit les événements dans l'outbox puis s'arrête (docs/RUNBOOKS.md). Rejouable.
if (args.Contains("republish-consents", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RepublishConsentsCommand, Result<int>>>();
    var published = await handler.HandleAsync(new RepublishConsentsCommand(), CancellationToken.None);
    if (published.IsFailure)
    {
        Console.Error.WriteLine($"republish-consents failed: {published.Error.Code}");
        return 1;
    }

    Console.WriteLine($"republish-consents: {published.Value} consent event(s) written to the outbox.");
    return 0;
}

app.UseSharedApiDefaults();

await app.RunAsync();
return 0;

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
