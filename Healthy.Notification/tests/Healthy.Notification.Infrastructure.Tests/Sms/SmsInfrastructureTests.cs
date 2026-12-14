using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Notification.Infrastructure.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests.Sms;

public sealed class SmsInfrastructureTests
{
    private static ServiceProvider Build(string? provider, string environment = "Development", string? smtpHost = "mailpit")
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=t;Username=t;Password=t",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/"
        };
        if (provider is not null)
            values["Sms:Provider"] = provider;
        if (smtpHost is not null)
            values["Email:Smtp:Host"] = smtpHost;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(configuration, new FakeEnvironment(environment));
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Given_SimulatorProvider_When_ResolvingTheSender_Then_InMemorySimulator() =>
        Build("Simulator").GetRequiredService<ISmsSender>().ShouldBeOfType<SimulatorSmsSender>();

    [Theory]
    [InlineData("Mailpit")]
    [InlineData(null)]
    public void Given_MailpitOrDefaultProvider_When_ResolvingTheSender_Then_MailpitSimulator(string? provider) =>
        Build(provider).GetRequiredService<ISmsSender>().ShouldBeOfType<MailpitSmsSender>();

    [Fact]
    public void Given_SimulatorProviderInProduction_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Simulator", Environments.Production)).Message.ShouldContain("Production");

    [Theory]
    [InlineData("Mailpit")]
    [InlineData(null)]
    public void Given_ProductionEnvironment_When_SmsProviderIsMailpit_Then_StartupFails(string? provider) =>
        Should.Throw<InvalidOperationException>(() => Build(provider, Environments.Production)).Message.ShouldContain("Production");

    [Fact]
    public void Given_UnknownProvider_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Http")).Message.ShouldContain("Sms:Provider");

    [Fact]
    public void Given_MailpitWithoutSmtpHost_When_ResolvingTheSender_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Build("Mailpit", smtpHost: null).GetRequiredService<ISmsSender>()).Message.ShouldContain("Email:Smtp:Host");

    [Theory]
    [InlineData("+2250700000001", "2250700000001@sms.seneya.local")]
    [InlineData("+225 07 00 00 00 01", "2250700000001@sms.seneya.local")]
    public void Given_Phone_When_BuildingTheMailpitRecipient_Then_DigitsOnlyAtTheSimulatedDomain(string phone, string expected) =>
        MailpitSmsSender.ToRecipientAddress(phone).ShouldBe(expected);

    [Fact]
    public async Task Given_Simulator_When_Sending_Then_MessageIsKept()
    {
        var sender = new SimulatorSmsSender();

        await sender.SendAsync(new SmsMessage("+2250700000001", "Texte"));

        sender.Sent.ShouldHaveSingleItem().To.ShouldBe("+2250700000001");
    }

    [Fact]
    public async Task Given_ContactAndLog_When_AddedThenRead_Then_TheyAreReturnedAndLogHasUniqueEventKey()
    {
        await using var context = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var repository = new PatientContactRepository(context);
        var contact = PatientContact.Create(Guid.NewGuid(), "+2250700000001", DateTime.UtcNow);
        var eventId = Guid.NewGuid();
        await repository.AddAsync(contact);
        await repository.AddSmsAsync(SmsLog.Sent(eventId, "account-deleted", "p-1", contact.Id, "+***01", DateTime.UtcNow));
        await context.SaveChangesAsync();

        (await repository.GetAsync(contact.Id))!.Phone.ShouldBe("+2250700000001");
        (await repository.SmsExistsAsync(eventId, "account-deleted", "p-1")).ShouldBeTrue();
        (await repository.SmsExistsAsync(eventId, "account-deleted", "p-2")).ShouldBeFalse();

        contact.Purge();
        await context.SaveChangesAsync();
        var tombstone = (await repository.GetAsync(contact.Id)).ShouldNotBeNull();
        tombstone.IsPurged.ShouldBeTrue();
        tombstone.Phone.ShouldBeEmpty();
    }

    [Fact]
    public void Given_Model_When_Inspecting_PatientContacts_Then_APurgedRowMustHaveNoPhone()
    {
        using var context = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var constraint = context.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model.FindEntityType(typeof(PatientContact))!.GetCheckConstraints().ShouldHaveSingleItem();

        constraint.Name.ShouldBe("CK_PatientContacts_PurgedHasNoPhone");
        constraint.Sql.ShouldContain("DeletedAt");
    }
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Healthy.Notification.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
