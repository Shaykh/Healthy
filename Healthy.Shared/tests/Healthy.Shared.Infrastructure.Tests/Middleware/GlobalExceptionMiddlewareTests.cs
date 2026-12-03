using System.Net;
using System.Text.Json;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Middleware;

public sealed class GlobalExceptionMiddlewareTests
{
    private readonly Mock<RequestDelegate> _nextMock;
    private readonly Mock<ILogger<GlobalExceptionMiddleware>> _loggerMock;
    private readonly Mock<IHostEnvironment> _environmentMock;
    private readonly Mock<ICorrelationIdAccessor> _correlationIdAccessorMock;

    public GlobalExceptionMiddlewareTests()
    {
        _nextMock = new Mock<RequestDelegate>();
        _loggerMock = new Mock<ILogger<GlobalExceptionMiddleware>>();
        _environmentMock = new Mock<IHostEnvironment>();
        _correlationIdAccessorMock = new Mock<ICorrelationIdAccessor>();
        _correlationIdAccessorMock.Setup(x => x.GetCorrelationId()).Returns("test-correlation-id");
    }

    [Fact]
    public async Task InvokeAsync_WhenNextDoesNotThrow_ShouldCallNextAndNotModifyResponse()
    {
        var context = CreateContext();
        _nextMock
            .Setup(n => n.Invoke(It.IsAny<HttpContext>()))
            .Returns(Task.CompletedTask);

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        _nextMock.Verify(n => n.Invoke(context), Times.Once);
        context.Response.StatusCode.ShouldBe(200);
        context.Response.ContentType.ShouldBeNull();
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrows_ShouldReturn500AndProblemDetails()
    {
        var context = CreateContext();
        var exception = new InvalidOperationException("Something broke.");
        _nextMock
            .Setup(n => n.Invoke(It.IsAny<HttpContext>()))
            .ThrowsAsync(exception);
        _environmentMock.Setup(e => e.EnvironmentName).Returns("Production");

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        context.Response.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
        context.Response.ContentType.ShouldBe("application/problem+json");

        var body = await ReadResponseBodyAsync(context);
        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        problem.GetProperty("title").GetString().ShouldBe("An unexpected error occurred");
        problem.GetProperty("status").GetInt32().ShouldBe(500);
        problem.GetProperty("detail").GetString().ShouldBe("An unexpected error occurred. Please try again later.");
        problem.TryGetProperty("extensions", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrows_ShouldReturnC11CodeCategoryTypeAndCorrelationId()
    {
        var context = CreateContext();
        _nextMock.Setup(n => n.Invoke(It.IsAny<HttpContext>())).ThrowsAsync(new InvalidOperationException("secret SQL text"));
        _environmentMock.Setup(e => e.EnvironmentName).Returns("Production");

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        var body = await ReadResponseBodyAsync(context);
        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        problem.GetProperty("code").GetString().ShouldBe("common.internal");
        problem.GetProperty("category").GetString().ShouldBe("Internal");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/common.internal");
        problem.GetProperty("correlationId").GetString().ShouldBe("test-correlation-id");
        body.ShouldNotContain("secret SQL text");
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrowsInDevelopment_ShouldNotIncludeExceptionMessageInDetail()
    {
        var context = CreateContext();
        var exception = new InvalidOperationException("Dev-only detail.");
        _nextMock.Setup(n => n.Invoke(It.IsAny<HttpContext>())).ThrowsAsync(exception);
        _environmentMock.Setup(e => e.EnvironmentName).Returns("Development");

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        var body = await ReadResponseBodyAsync(context);
        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        problem.GetProperty("detail").GetString().ShouldBe("An unexpected error occurred. Please try again later.");
        body.ShouldNotContain("Dev-only detail.");
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrowsInDevelopment_ShouldNotIncludeExceptionInfoInResponse()
    {
        var context = CreateContext();
        var exception = new InvalidOperationException("Oops.");
        _nextMock.Setup(n => n.Invoke(It.IsAny<HttpContext>())).ThrowsAsync(exception);
        _environmentMock.Setup(e => e.EnvironmentName).Returns("Development");

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        context.Response.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
        context.Response.ContentType.ShouldBe("application/problem+json");

        var body = await ReadResponseBodyAsync(context);
        // Décision du 03/12/2026 : ni message, ni type, ni pile d'exception dans la réponse, même en Development (ils restent dans les journaux).
        body.ShouldNotContain(typeof(InvalidOperationException).FullName!);
        body.ShouldNotContain("Oops.");
        body.ShouldNotContain("stackTrace");
        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        problem.GetProperty("detail").GetString().ShouldBe("An unexpected error occurred. Please try again later.");
        problem.GetProperty("correlationId").GetString().ShouldBe("test-correlation-id");
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrows_ShouldLogError()
    {
        var context = CreateContext();
        var exception = new ApplicationException("Logged.");
        _nextMock.Setup(n => n.Invoke(It.IsAny<HttpContext>())).ThrowsAsync(exception);
        _environmentMock.Setup(e => e.EnvironmentName).Returns("Production");

        var sut = new GlobalExceptionMiddleware(
            _loggerMock.Object,
            _environmentMock.Object,
            _correlationIdAccessorMock.Object);

        await sut.InvokeAsync(context, _nextMock.Object);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                exception,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<string> ReadResponseBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }
}
