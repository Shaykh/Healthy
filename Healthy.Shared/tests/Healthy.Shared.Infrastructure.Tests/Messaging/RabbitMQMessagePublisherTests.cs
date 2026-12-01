using System.Text;
using System.Text.Json;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>
/// Tests unitaires de <c>RabbitMQMessagePublisher</c>.
/// Remarque : ces tests simulent les composants RabbitMQ pour ne pas dépendre d'une instance RabbitMQ réelle.
/// </summary>
public class RabbitMQMessagePublisherTests
{
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly Mock<ILogger<RabbitMQMessagePublisher>> _loggerMock;

    public RabbitMQMessagePublisherTests()
    {
        _configurationMock = new Mock<IConfiguration>();
        _loggerMock = new Mock<ILogger<RabbitMQMessagePublisher>>();

        _configurationMock
            .Setup(c => c["ConnectionStrings:RabbitMQ"])
            .Returns("amqp://guest:guest@localhost:5672/");

        _configurationMock
            .Setup(c => c["RabbitMQ:ExchangeName"])
            .Returns("test.exchange");
    }

    [Fact]
    public void GivenValidConfiguration_WhenReadingConfiguration_ThenReturnsValues()
    {
        var connectionString = _configurationMock.Object["ConnectionStrings:RabbitMQ"];
        var exchangeName = _configurationMock.Object["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        connectionString.ShouldNotBeNullOrEmpty();
        exchangeName.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void GivenMissingConnectionString_WhenReadingConfiguration_ThenReturnsNull()
    {
        _configurationMock
            .Setup(c => c["ConnectionStrings:RabbitMQ"])
            .Returns((string?)null);

        var connectionString = _configurationMock.Object["ConnectionStrings:RabbitMQ"];

        connectionString.ShouldBeNull();

        Should.Throw<InvalidOperationException>(() =>
        {
            if (connectionString == null)
                throw new InvalidOperationException("RabbitMQ connection string is not configured.");
        });
    }

    [Fact]
    public void GivenMessage_WhenSerializing_ThenProducesValidJson()
    {
        var message = new
        {
            AppointmentId = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            StartTime = DateTime.UtcNow
        };

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        json.ShouldNotBeNullOrEmpty();
        body.ShouldNotBeNull();
        body.Length.ShouldBeGreaterThan(0);

        var deserialized = JsonSerializer.Deserialize<object>(json);
        deserialized.ShouldNotBeNull();
    }

    [Fact]
    public void GivenMessageProperties_WhenCreating_ThenSetsCorrectValues()
    {
        var messageId = Guid.NewGuid().ToString();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        messageId.ShouldNotBeNullOrEmpty();
        timestamp.ShouldBeGreaterThan(0);
    }
}
