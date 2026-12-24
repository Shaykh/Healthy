using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Delivery;
using Healthy.Notification.Infrastructure.Sms;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests;

/// <summary>Configuration des rappels, tâche périodique, mode d'échec du simulateur (CT-16-010).</summary>
public sealed class AppointmentNotificationHostingTests
{
    private static ServiceCollection Services(Dictionary<string, string?> values, string environment = "Development")
    {
        values.TryAdd("ConnectionStrings:DefaultConnection", "Host=localhost;Database=t;Username=t;Password=t");
        values.TryAdd("ConnectionStrings:RabbitMQ", "amqp://guest:guest@localhost:5672/");
        values.TryAdd("Email:Smtp:Host", "mailpit");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(new ConfigurationBuilder().AddInMemoryCollection(values).Build(), new FakeEnvironment(environment));
        return services;
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("false", false)]
    public void Given_DeliveryEnabledSetting_When_Registering_Then_TheTaskIsHostedOrNot(string? enabled, bool expected)
    {
        var values = new Dictionary<string, string?>();
        if (enabled is not null)
            values["Notification:Delivery:Enabled"] = enabled;

        Services(values).Any(d => d.ImplementationType == typeof(NotificationDeliveryHostedService)).ShouldBe(expected);
    }

    [Fact]
    public void Given_Configuration_When_ResolvingTheOptions_Then_DefaultsAndOverridesApply()
    {
        var defaults = Services([]).BuildServiceProvider().GetRequiredService<AppointmentNotificationOptions>();
        defaults.PatientWebBaseUrl.ShouldBe("http://localhost:4201");
        defaults.RetryDelays.ShouldBe([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)]);

        var configured = Services(new()
        {
            ["Notification:PatientWebBaseUrl"] = "https://patient.test",
            ["Notification:Delivery:RetryDelays:0"] = "00:00:01",
            ["Notification:Delivery:RetryDelays:1"] = "00:00:02"
        }).BuildServiceProvider().GetRequiredService<AppointmentNotificationOptions>();
        configured.PatientWebBaseUrl.ShouldBe("https://patient.test");
        configured.RetryDelays.ShouldBe([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)]);
    }

    [Theory]
    [InlineData("Simulator", "provider_error")]
    [InlineData("Simulator", "timeout")]
    [InlineData("Mailpit", "invalid_recipient")]
    public async Task Given_FailureMode_When_Sending_Then_ItFailsWithThatCode(string provider, string mode)
    {
        var sender = Services(new() { ["Sms:Provider"] = provider, ["Sms:FailureMode"] = mode }).BuildServiceProvider().GetRequiredService<ISmsSender>();

        var exception = await Should.ThrowAsync<SmsSendException>(() => sender.SendAsync(new SmsMessage("+2250700000001", "x")));

        exception.ReasonCode.ShouldBe(mode);
    }

    [Theory]
    [InlineData("Production")]
    public void Given_FailureModeInProduction_When_Registering_Then_Throws(string environment) =>
        Should.Throw<InvalidOperationException>(() => Services(new() { ["Sms:Provider"] = "Mailpit", ["Sms:FailureMode"] = "timeout" }, environment))
            .Message.ShouldContain("Production");

    [Fact]
    public void Given_UnknownFailureMode_When_Registering_Then_Throws() =>
        Should.Throw<InvalidOperationException>(() => Services(new() { ["Sms:FailureMode"] = "boom" })).Message.ShouldContain("Sms:FailureMode");

    [Fact]
    public async Task Given_UnreachableSmtp_When_SendingByMailpit_Then_ProviderError()
    {
        var sender = Services(new() { ["Email:Smtp:Host"] = "127.0.0.1", ["Email:Smtp:Port"] = "1" }).BuildServiceProvider().GetRequiredService<ISmsSender>();

        var exception = await Should.ThrowAsync<SmsSendException>(() => sender.SendAsync(new SmsMessage("+2250700000001", "x")));

        exception.ReasonCode.ShouldBe(DeliveryFailureReasons.ProviderError);
    }

    [Fact]
    public async Task Given_ADeliveryThatFails_When_TheTaskPasses_Then_ItSurvivesAndRunsTheDelivery()
    {
        var delivery = new ThrowingDelivery();
        var services = new ServiceCollection();
        services.AddScoped<INotificationDelivery>(_ => delivery);
        await using var provider = services.BuildServiceProvider();
        var hosted = new NotificationDeliveryHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(), TimeSpan.FromMilliseconds(20), NullLogger<NotificationDeliveryHostedService>.Instance);

        await hosted.StartAsync(default);
        for (var i = 0; i < 200 && delivery.Passes < 2; i++)
            await Task.Delay(20);
        await hosted.StopAsync(default);

        delivery.Passes.ShouldBeGreaterThanOrEqualTo(2);
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = string.Empty;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class ThrowingDelivery : INotificationDelivery
    {
        public int Passes;

        public Task DispatchAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> RunDueAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Passes);
            throw new InvalidOperationException("database down");
        }
    }
}
