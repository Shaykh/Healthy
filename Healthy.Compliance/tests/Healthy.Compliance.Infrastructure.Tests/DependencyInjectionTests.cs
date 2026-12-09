using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Compliance.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    private static ServiceProvider Build(string? provider, string environment = "Development")
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=t;Username=t;Password=t",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["DocumentStore:AccessKey"] = "ak",
            ["DocumentStore:SecretKey"] = "sk"
        };
        if (provider is not null)
            values["DocumentStore:Provider"] = provider;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(configuration, new FakeEnvironment(environment));
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Given_SimulatorProvider_When_ResolvingTheStore_Then_Simulator() =>
        Build("Simulator").GetRequiredService<IDocumentStore>().ShouldBeOfType<SimulatorDocumentStore>();

    [Theory]
    [InlineData("S3")]
    [InlineData(null)]
    public void Given_S3OrDefaultProvider_When_ResolvingTheStore_Then_S3Adapter(string? provider) =>
        Build(provider).GetRequiredService<IDocumentStore>().ShouldBeOfType<S3DocumentStore>();

    [Fact]
    public void Given_SimulatorProviderInProduction_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Simulator", Environments.Production)).Message.ShouldContain("Production");

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public void Given_SimulatorProviderOutsideProduction_When_Registering_Then_Simulator(string environment) =>
        Build("Simulator", environment).GetRequiredService<IDocumentStore>().ShouldBeOfType<SimulatorDocumentStore>();

    [Fact]
    public void Given_UnknownProvider_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Azure")).Message.ShouldContain("DocumentStore:Provider");

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Healthy.Compliance.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
