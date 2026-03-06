using Healthy.Shared.Application.Behaviors;
using Healthy.Shared.Application.Logging;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Common;

public class LoggingBehaviorTests
{
    private static ICorrelationIdProvider CreateCorrelationIdProvider(string? correlationId = null)
    {
        var mock = new Mock<ICorrelationIdProvider>();
        mock.Setup(x => x.GetCorrelationId()).Returns(correlationId);
        return mock.Object;
    }

    [Fact]
    public async Task GivenRequest_WhenHandling_ThenLogsStartAndEnd()
    {
        // Arrange
        var loggerMock = new Mock<ILogger<LoggingBehavior<TestRequest, TestResponse>>>();
        var correlationIdProvider = CreateCorrelationIdProvider("corr-123");
        var behavior = new LoggingBehavior<TestRequest, TestResponse>(loggerMock.Object, correlationIdProvider);
        var request = new TestRequest();
        var response = new TestResponse { Value = "Test" };

        RequestHandlerDelegate<TestResponse> next = async (ct) => response;

        // Act
        var result = await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        result.ShouldBe(response);
        loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("[START]")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);

        loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("[END]")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenException_WhenHandling_ThenLogsError()
    {
        // Arrange
        var loggerMock = new Mock<ILogger<LoggingBehavior<TestRequest, TestResponse>>>();
        var correlationIdProvider = CreateCorrelationIdProvider();
        var behavior = new LoggingBehavior<TestRequest, TestResponse>(loggerMock.Object, correlationIdProvider);
        var request = new TestRequest();
        var exception = new InvalidOperationException("Test exception");

        RequestHandlerDelegate<TestResponse> next = async (ct) => throw exception;

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await behavior.Handle(request, next, CancellationToken.None));

        loggerMock.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("[ERROR]")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    // Test request and response
    public sealed class TestRequest : IRequest<TestResponse>
    {
    }

    public sealed class TestResponse
    {
        public string Value { get; set; } = string.Empty;
    }
}
