using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application;
using Healthy.Patient.Application.Commands.RepublishProfiles;
using Healthy.Patient.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Patient API");
builder.Services.AddApplicationServices();
builder.Services.AddScoped<CancelPendingDeletionFilter>();
builder.Services.AddScoped<LegacyStaffSystemAccessFilter>();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
// Commande de rattrapage (itération 16) : `dotnet Healthy.Patient.Api.dll republish-profiles` écrit les événements dans l'outbox puis s'arrête (docs/RUNBOOKS.md). Rejouable.
if (args.Contains("republish-profiles", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RepublishProfilesCommand, Result<int>>>();
    var published = await handler.HandleAsync(new RepublishProfilesCommand(), CancellationToken.None);
    if (published.IsFailure)
    {
        Console.Error.WriteLine($"republish-profiles failed: {published.Error.Code}");
        return 1;
    }

    Console.WriteLine($"republish-profiles: {published.Value} profile event(s) written to the outbox.");
    return 0;
}

app.UseSharedApiDefaults();

await app.RunAsync();
return 0;

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
