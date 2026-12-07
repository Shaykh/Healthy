using Healthy.Shared.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Web.Tests.ApiDefaults;

/// <remarks>
/// Les tests fixent <c>Authentication:Realms:*:Authority</c> : hors Development, l'absence d'Authority fait échouer le démarrage (REV-02-003).
/// </remarks>
public sealed class ApiDefaultsExtensionsTests
{
    [Fact]
    public void Given_NoAuthorityOutsideDevelopment_When_AddingSharedApiDefaults_Then_Throws()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowAnyOrigin"] = "true" });

        Should.Throw<InvalidOperationException>(() => builder.AddSharedApiDefaults("Test API"))
            .Message.ShouldContain("At least one token issuer is required outside Development");
    }

    [Fact]
    public void Given_NoAuthorityInDevelopment_When_AddingSharedApiDefaults_Then_DoesNotThrow()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowAnyOrigin"] = "true" });

        Should.NotThrow(() => builder.AddSharedApiDefaults("Test API"));
    }

    [Fact]
    public void AddSharedApiDefaults_ReturnsSameBuilder()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowAnyOrigin"] = "true",
            ["Authentication:Realms:Professionals:Authority"] = "https://keycloak.test/realms/healthy",
            ["Authentication:Audience"] = "healthy-api"
        });

        var result = builder.AddSharedApiDefaults("Test API");

        result.ShouldBeSameAs(builder);
    }

    [Fact]
    public void AddSharedApiDefaults_ThenBuild_AndUseSharedApiDefaults_DoesNotThrow()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowAnyOrigin"] = "true",
            ["Authentication:Realms:Professionals:Authority"] = "https://keycloak.test/realms/healthy",
            ["Authentication:Audience"] = "healthy-api"
        });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddHealthChecks();

        using var app = builder.Build();

        app.UseSharedApiDefaults();
    }

    [Fact]
    public void UseSharedApiDefaults_ReturnsSameApp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowAnyOrigin"] = "true",
            ["Authentication:Realms:Professionals:Authority"] = "https://keycloak.test/realms/healthy",
            ["Authentication:Audience"] = "healthy-api"
        });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddHealthChecks();
        using var app = builder.Build();

        var result = app.UseSharedApiDefaults();

        result.ShouldBeSameAs(app);
    }
}
