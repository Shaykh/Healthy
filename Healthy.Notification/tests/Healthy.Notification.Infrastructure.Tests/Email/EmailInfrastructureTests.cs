using Healthy.Notification.Application.Email;
using Healthy.Notification.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests.Email;

public sealed class EmailInfrastructureTests
{
    private static ServiceProvider Build(string? provider, string environment = "Development", string? teamEmail = null, string? smtpHost = "mailpit")
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=t;Username=t;Password=t",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/"
        };
        if (provider is not null)
            values["Email:Provider"] = provider;
        if (smtpHost is not null)
            values["Email:Smtp:Host"] = smtpHost;
        if (teamEmail is not null)
            values["Notification:VerificationTeamEmail"] = teamEmail;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(configuration, new FakeEnvironment(environment));
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Given_SimulatorProvider_When_ResolvingTheSender_Then_Simulator() =>
        Build("Simulator").GetRequiredService<IEmailSender>().ShouldBeOfType<SimulatorEmailSender>();

    [Theory]
    [InlineData("Smtp")]
    [InlineData(null)]
    public void Given_SmtpOrDefaultProvider_When_ResolvingTheSender_Then_SmtpAdapter(string? provider) =>
        Build(provider).GetRequiredService<IEmailSender>().ShouldBeOfType<SmtpEmailSender>();

    [Fact]
    public void Given_SimulatorProviderInProduction_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Simulator", Environments.Production)).Message.ShouldContain("Production");

    [Fact]
    public void Given_UnknownProvider_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Sendgrid")).Message.ShouldContain("Email:Provider");

    [Fact]
    public void Given_SmtpWithoutHost_When_ResolvingTheSender_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Smtp", smtpHost: null).GetRequiredService<IEmailSender>()).Message.ShouldContain("Email:Smtp:Host");

    [Fact]
    public void Given_TeamEmailConfigured_When_Resolving_Then_AddressIsExposed() =>
        Build("Simulator", teamEmail: "verification@seneya.test").GetRequiredService<IVerificationTeamAddress>().Address.ShouldBe("verification@seneya.test");

    [Fact]
    public void Given_NoTeamEmail_When_Resolving_Then_AddressIsNull() =>
        Build("Simulator").GetRequiredService<IVerificationTeamAddress>().Address.ShouldBeNull();

    [Fact]
    public async Task Given_Simulator_When_Sending_Then_MessageIsKept()
    {
        var sender = new SimulatorEmailSender();

        await sender.SendAsync(new EmailMessage("a@b.ci", "Sujet", "Corps"));

        sender.Sent.ShouldHaveSingleItem().To.ShouldBe("a@b.ci");
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Healthy.Notification.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
