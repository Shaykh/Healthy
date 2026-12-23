using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;
using Healthy.Staff.Api.Json;
using Healthy.Staff.Application;
using Healthy.Staff.Application.Commands.RepublishDirectory;
using Healthy.Staff.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Staff API");
builder.Services.AddApplicationServices();
builder.Services.AddStaffJsonOptions();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();

// Commande d'exploitation (REV-14-003) : `dotnet Healthy.Staff.Api.dll republish-directory` republie dans l'outbox l'état de chaque professionnel, de chaque acte
// et de chaque appartenance (`staff.professional-profile-changed`, `staff.act-changed`, `staff.membership-changed`) puis s'arrête, sans démarrer le serveur HTTP ni les consommateurs (docs/RUNBOOKS.md). Les événements
// partent au prochain démarrage du service.
if (args.Contains("republish-directory", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RepublishDirectoryCommand, Result<RepublishDirectoryResult>>>();
    var republished = await handler.HandleAsync(new RepublishDirectoryCommand(), CancellationToken.None);
    if (republished.IsFailure)
    {
        Console.Error.WriteLine($"republish-directory failed: {republished.Error.Code}");
        return 1;
    }

    Console.WriteLine($"republish-directory: {republished.Value.Professionals} professional(s), {republished.Value.Acts} act(s) and {republished.Value.Memberships} membership(s) queued.");
    return 0;
}

app.UseSharedApiDefaults();

await app.RunAsync();
return 0;

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
