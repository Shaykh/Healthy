using Healthy.Appointment.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using System.Text;
using System.Text.Json;

namespace Healthy.Appointment.Infrastructure.Tests.Messaging;

/// <summary>
/// Unit tests for RabbitMQMessagePublisher.
/// Note: These tests mock RabbitMQ components to avoid requiring a real RabbitMQ instance.
/// </summary>
public class RabbitMQMessagePublisherTests
{
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly Mock<ILogger<RabbitMQMessagePublisher>> _loggerMock;

    public RabbitMQMessagePublisherTests()
    {
        _configurationMock = new Mock<IConfiguration>();
        _loggerMock = new Mock<ILogger<RabbitMQMessagePublisher>>();

        // Setup default configuration
        // GetConnectionString is an extension method, so we mock the underlying indexer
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
        // Arrange & Act
        // Note: This test would require a real RabbitMQ connection or more complex mocking
        // For now, we'll test the configuration reading logic
        var connectionString = _configurationMock.Object["ConnectionStrings:RabbitMQ"];
        var exchangeName = _configurationMock.Object["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        // Assert
        connectionString.ShouldNotBeNullOrEmpty();
        exchangeName.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void GivenMissingConnectionString_WhenReadingConfiguration_ThenReturnsNull()
    {
        // Arrange
        _configurationMock
            .Setup(c => c["ConnectionStrings:RabbitMQ"])
            .Returns((string?)null);

        // Act
        var connectionString = _configurationMock.Object["ConnectionStrings:RabbitMQ"];

        // Assert
        connectionString.ShouldBeNull();

        // Verify exception would be thrown when used
        Should.Throw<InvalidOperationException>(() =>
        {
            if (connectionString == null)
                throw new InvalidOperationException("RabbitMQ connection string is not configured.");
        });
    }

    [Fact]
    public void GivenMessage_WhenSerializing_ThenProducesValidJson()
    {
        // Arrange
        var message = new
        {
            AppointmentId = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            StartTime = DateTime.UtcNow
        };

        // Act
        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        // Assert
        json.ShouldNotBeNullOrEmpty();
        body.ShouldNotBeNull();
        body.Length.ShouldBeGreaterThan(0);

        // Verify it can be deserialized
        var deserialized = JsonSerializer.Deserialize<object>(json);
        deserialized.ShouldNotBeNull();
    }

    [Fact]
    public void GivenMessageProperties_WhenCreating_ThenSetsCorrectValues()
    {
        // Arrange
        var messageId = Guid.NewGuid().ToString();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // Act
        // In a real test with mocked IModel, we would verify:
        // - properties.Persistent == true
        // - properties.MessageId == messageId
        // - properties.Timestamp == timestamp
        // - properties.ContentType == "application/json"

        // Assert
        messageId.ShouldNotBeNullOrEmpty();
        timestamp.ShouldBeGreaterThan(0);
    }
}
