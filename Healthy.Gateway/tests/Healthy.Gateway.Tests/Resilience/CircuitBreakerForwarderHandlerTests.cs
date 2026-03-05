using System.Net;
using Healthy.Gateway.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Polly.CircuitBreaker;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Resilience;

public class CircuitBreakerForwarderHandlerTests
{
    [Fact]
    public async Task SendAsync_WhenInnerReturnsSuccess_ReturnsResponse()
    {
        var handler = CreateHandler(new CircuitBreakerOptions { MinimumThroughput = 10 });
        var expected = new HttpResponseMessage(HttpStatusCode.OK);
        handler.InnerHandler = new MockHttpMessageHandler(expected);
        using var invoker = new HttpMessageInvoker(handler);

        var response = await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "https://backend/api"),
            CancellationToken.None);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldBeSameAs(expected);
    }

    [Fact]
    public async Task SendAsync_WhenCircuitOpen_Returns503WithoutCallingInner()
    {
        var opts = new CircuitBreakerOptions
        {
            FailureRatio = 1.0,
            MinimumThroughput = 2,
            SamplingDurationSeconds = 10,
            BreakDurationSeconds = 60
        };
        var inner = new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var handler = CreateHandler(opts);
        handler.InnerHandler = inner;
        using var invoker = new HttpMessageInvoker(handler);

        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None);
        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None);
        var third = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None);

        third.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (third.ReasonPhrase ?? "").ShouldContain("Circuit breaker");
        inner.CallCount.ShouldBe(2);
    }

    [Fact]
    public async Task SendAsync_WhenInnerThrowsHttpRequestException_CountsAsFailure()
    {
        var opts = new CircuitBreakerOptions
        {
            FailureRatio = 1.0,
            MinimumThroughput = 2,
            SamplingDurationSeconds = 10,
            BreakDurationSeconds = 60
        };
        var inner = new MockHttpMessageHandler(new HttpRequestException("Connection failed"));
        var handler = CreateHandler(opts);
        handler.InnerHandler = inner;
        using var invoker = new HttpMessageInvoker(handler);

        try { await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None); } catch (HttpRequestException) { }
        try { await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None); } catch (HttpRequestException) { }
        var third = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://backend/api"), CancellationToken.None);

        third.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        inner.CallCount.ShouldBe(2);
    }

    private static CircuitBreakerForwarderHandler CreateHandler(CircuitBreakerOptions options)
    {
        var opts = Options.Create(options);
        var logger = new Mock<ILogger<CircuitBreakerForwarderHandler>>().Object;
        return new CircuitBreakerForwarderHandler(opts, logger);
    }

    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage? _response;
        private readonly Exception? _exception;

        public int CallCount { get; private set; }

        public MockHttpMessageHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        public MockHttpMessageHandler(Exception exception)
        {
            _exception = exception;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            if (_exception != null)
                throw _exception;
            return Task.FromResult(_response!);
        }
    }
}
