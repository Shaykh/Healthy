using System.Security.Cryptography;
using System.Text;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Healthy.Payment.Api.Tests;

/// <summary>L'hôte réel de Payment pose la clé d'empreinte d'idempotence : sans elle, le numéro payeur se retrouverait par essais (REV-17-004).</summary>
public sealed class IdempotencyFingerprintKeyTests
{
    private static byte[] KeyOfHost(string secret)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Development);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=test;Username=test;Password=test");
            builder.UseSetting("ConnectionStrings:PaymentSystem", "Host=localhost;Database=test;Username=system;Password=test");
            builder.UseSetting("ConnectionStrings:RabbitMQ", "amqp://guest:guest@localhost:5672/");
            builder.UseSetting("RabbitMQ:ExchangeName", "unit-test-exchange");
            builder.UseSetting("Payment:Provider", "Simulator");
            builder.UseSetting("Payment:Webhook:Secret", secret);
            // Aucune tâche de fond : ni base ni courtier dans ce test.
            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());
        });
        var key = factory.Services.GetRequiredService<IOptions<IdempotencyOptions>>().Value.FingerprintKey;
        return key.ShouldNotBeNull();
    }

    [Fact]
    public void Given_ThePaymentHost_When_Built_Then_TheFingerprintKeyIsDerivedFromTheWebhookSecretAndIsNotTheSecret()
    {
        var key = KeyOfHost("first-test-secret");

        key.Length.ShouldBe(HMACSHA256.HashSizeInBytes);
        key.ShouldNotBe(Encoding.UTF8.GetBytes("first-test-secret"));
        KeyOfHost("first-test-secret").ShouldBe(key);
        KeyOfHost("other-test-secret").ShouldNotBe(key);
    }
}
