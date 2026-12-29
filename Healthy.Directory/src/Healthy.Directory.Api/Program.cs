using Healthy.Directory.Application;
using Healthy.Directory.Application.Commands.PublishSettings;
using Healthy.Directory.Application.Commands.PublishSites;
using Healthy.Directory.Application.Commands.RebuildSearch;
using Healthy.Directory.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Directory API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();

// Commande d'exploitation (D3) : `dotnet Healthy.Directory.Api.dll rebuild-search` reconstruit la projection de recherche puis s'arrête, sans démarrer le serveur HTTP
// ni les consommateurs (docs/RUNBOOKS.md). L'option `--republish` republie aussi une fiche vers Patient par cible (REV-14-003). Les événements de fiche sont écrits dans l'outbox, publiés au prochain démarrage du service.
if (args.Contains("rebuild-search", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RebuildSearchCommand, Result<int>>>();
    var rebuilt = await handler.HandleAsync(new RebuildSearchCommand(Republish: args.Contains("--republish", StringComparer.Ordinal)), CancellationToken.None);
    if (rebuilt.IsFailure)
    {
        Console.Error.WriteLine($"rebuild-search failed: {rebuilt.Error.Code}");
        return 1;
    }

    Console.WriteLine($"rebuild-search: {rebuilt.Value} establishment(s) rebuilt.");
    return 0;
}

// Commande de rattrapage (itération 15, D4) : `dotnet Healthy.Directory.Api.dll publish-sites` écrit dans l'outbox un `directory.site-changed` par site existant (alimentation de la
// projection `sites` d'Appointment), puis s'arrête ; les événements partent au prochain démarrage du service (docs/RUNBOOKS.md). Idempotente.
if (args.Contains("publish-sites", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PublishSitesCommand, Result<int>>>();
    var published = await handler.HandleAsync(new PublishSitesCommand(), CancellationToken.None);
    if (published.IsFailure)
    {
        Console.Error.WriteLine($"publish-sites failed: {published.Error.Code}");
        return 1;
    }

    Console.WriteLine($"publish-sites: {published.Value} site event(s) written to the outbox.");
    return 0;
}

// Commande de rattrapage (itération 17, D5) : `dotnet Healthy.Directory.Api.dll publish-settings` écrit dans l'outbox un `directory.establishment-settings-changed` par établissement (version en
// vigueur, pour le pourcentage d'acompte d'Appointment), puis s'arrête ; les événements partent au prochain démarrage du service. Idempotente.
if (args.Contains("publish-settings", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PublishSettingsCommand, Result<int>>>();
    var published = await handler.HandleAsync(new PublishSettingsCommand(), CancellationToken.None);
    if (published.IsFailure)
    {
        Console.Error.WriteLine($"publish-settings failed: {published.Error.Code}");
        return 1;
    }

    Console.WriteLine($"publish-settings: {published.Value} settings event(s) written to the outbox.");
    return 0;
}

app.UseSharedApiDefaults();

await app.RunAsync();
return 0;

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
