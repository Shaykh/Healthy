using Healthy.Shared.Infrastructure.Messaging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

public sealed class ProcessedMessageStoreInMemoryTests
{
    [Fact]
    public void HasBeenProcessed_WhenNeverMarked_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.HasBeenProcessed("msg-1").ShouldBeFalse();
    }

    [Fact]
    public void HasBeenProcessed_WhenMarked_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.MarkProcessed("msg-1");
        store.HasBeenProcessed("msg-1").ShouldBeTrue();
    }

    [Fact]
    public void HasBeenProcessed_WhenNullOrEmpty_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.HasBeenProcessed(null!).ShouldBeFalse();
        store.HasBeenProcessed("").ShouldBeFalse();
    }

    [Fact]
    public void MarkProcessed_WhenNullOrEmpty_DoesNotThrow()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.MarkProcessed(null!);
        store.MarkProcessed("");
        store.HasBeenProcessed("").ShouldBeFalse();
    }

    [Fact]
    public void HasBeenProcessed_WhenDifferentMessageId_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.MarkProcessed("msg-1");
        store.HasBeenProcessed("msg-2").ShouldBeFalse();
        store.HasBeenProcessed("msg-1").ShouldBeTrue();
    }

    [Fact]
    public void TryClaim_WhenFirstTime_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.TryClaim("msg-1").ShouldBeTrue();
        store.HasBeenProcessed("msg-1").ShouldBeTrue();
    }

    [Fact]
    public void TryClaim_WhenAlreadyClaimed_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.TryClaim("msg-1").ShouldBeTrue();
        store.TryClaim("msg-1").ShouldBeFalse();
    }

    [Fact]
    public void RemoveClaim_AllowsClaimAgain()
    {
        var store = new ProcessedMessageStoreInMemory();
        store.TryClaim("msg-1").ShouldBeTrue();
        store.RemoveClaim("msg-1");
        store.HasBeenProcessed("msg-1").ShouldBeFalse();
        store.TryClaim("msg-1").ShouldBeTrue();
    }
}
