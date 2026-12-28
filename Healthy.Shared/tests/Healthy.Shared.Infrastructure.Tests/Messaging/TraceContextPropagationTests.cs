using System.Diagnostics;
using System.Text;
using Healthy.Shared.Infrastructure.Messaging;
using RabbitMQ.Client;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>Propagation du contexte de trace W3C dans les en-têtes des messages.</summary>
public sealed class TraceContextPropagationTests
{
    private const string TraceId = "0af7651916cd43dd8448eb211c80319c";
    private const string SpanId = "b7ad6b7169203331";

    [Fact]
    public void Given_ACurrentActivity_When_InjectingThenExtracting_Then_TheContextIsRestored()
    {
        using var activity = new Activity("publish").SetIdFormat(ActivityIdFormat.W3C);
        activity.TraceStateString = "vendor=1";
        activity.ActivityTraceFlags = ActivityTraceFlags.Recorded;
        activity.Start();
        var properties = new BasicProperties();

        TraceContextPropagation.Inject(properties);

        TraceContextPropagation.TryExtract(properties, out var context).ShouldBeTrue();
        context.TraceId.ShouldBe(activity.TraceId);
        context.SpanId.ShouldBe(activity.SpanId);
        context.TraceFlags.ShouldBe(ActivityTraceFlags.Recorded);
        context.TraceState.ShouldBe("vendor=1");
    }

    [Fact]
    public void Given_NoCurrentActivity_When_Injecting_Then_NoHeaderIsAdded()
    {
        Activity.Current = null;
        var properties = new BasicProperties();

        TraceContextPropagation.Inject(properties);

        properties.Headers.ShouldBeNull();
    }

    [Fact]
    public void Given_TextHeaders_When_Extracting_Then_TheyAreRead()
    {
        var properties = new BasicProperties
        {
            Headers = new Dictionary<string, object?> { ["traceparent"] = $"00-{TraceId}-{SpanId}-00", ["tracestate"] = Encoding.UTF8.GetBytes("vendor=2") }
        };

        TraceContextPropagation.TryExtract(properties, out var context).ShouldBeTrue();

        context.TraceId.ToHexString().ShouldBe(TraceId);
        context.TraceFlags.ShouldBe(ActivityTraceFlags.None);
        context.TraceState.ShouldBe("vendor=2");
    }

    [Fact]
    public void Given_NoTraceParentHeader_When_Extracting_Then_False() =>
        TraceContextPropagation.TryExtract(new BasicProperties { Headers = new Dictionary<string, object?>() }, out _).ShouldBeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("garbage")]
    [InlineData("01-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01")]
    [InlineData("00-0af7-b7ad6b7169203331-01")]
    [InlineData("00-0af7651916cd43dd8448eb211c80319c-b7ad-01")]
    [InlineData("00-zzf7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01")]
    public void Given_AnInvalidTraceParent_When_Parsing_Then_False(string? traceParent) =>
        TraceContextPropagation.TryParse(traceParent, null, out _).ShouldBeFalse();
}
