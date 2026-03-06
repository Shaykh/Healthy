using Healthy.Shared.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Web.Tests.ApiDefaults;

public sealed class ApiDefaultsExtensionsTests
{
    [Fact]
    public void AddSharedApiDefaults_ReturnsSameBuilder()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowAnyOrigin"] = "true"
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
            ["Cors:AllowAnyOrigin"] = "true"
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
            ["Cors:AllowAnyOrigin"] = "true"
        });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddHealthChecks();
        using var app = builder.Build();

        var result = app.UseSharedApiDefaults();

        result.ShouldBeSameAs(app);
    }
}
