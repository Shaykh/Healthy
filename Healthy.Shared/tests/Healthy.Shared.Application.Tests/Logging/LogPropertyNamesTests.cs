using Healthy.Shared.Application.Logging;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Logging;

/// <summary>
/// Garantit la stabilité des noms standard de propriétés de log, pour que la portée de log (par exemple <c>CorrelationIdMiddleware</c>)
/// et les gabarits de message restent synchronisés avec les destinations de logs (Elasticsearch, Seq).
/// </summary>
public sealed class LogPropertyNamesTests
{
    [Fact]
    public void CorrelationId_IsStable()
    {
        LogPropertyNames.CorrelationId.ShouldBe("CorrelationId");
    }

    [Fact]
    public void RequestName_IsStable()
    {
        LogPropertyNames.RequestName.ShouldBe("RequestName");
    }

    [Fact]
    public void RequestId_IsStable()
    {
        LogPropertyNames.RequestId.ShouldBe("RequestId");
    }

    [Fact]
    public void ElapsedMilliseconds_IsStable()
    {
        LogPropertyNames.ElapsedMilliseconds.ShouldBe("ElapsedMilliseconds");
    }

    [Fact]
    public void EventType_IsStable()
    {
        LogPropertyNames.EventType.ShouldBe("EventType");
    }

    [Fact]
    public void MessageId_IsStable()
    {
        LogPropertyNames.MessageId.ShouldBe("MessageId");
    }
}
