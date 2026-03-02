using Healthy.Shared.Infrastructure.Messaging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

public sealed class MessageRetryStoreInMemoryTests
{
    [Fact]
    public void GetAttemptCount_WhenNeverIncremented_ReturnsZero()
    {
        var store = new MessageRetryStoreInMemory();
        store.GetAttemptCount("msg-1").ShouldBe(0);
    }

    [Fact]
    public void IncrementAttempt_WhenCalled_IncreasesCount()
    {
        var store = new MessageRetryStoreInMemory();
        store.IncrementAttempt("msg-1");
        store.GetAttemptCount("msg-1").ShouldBe(1);
        store.IncrementAttempt("msg-1");
        store.GetAttemptCount("msg-1").ShouldBe(2);
    }

    [Fact]
    public void Remove_WhenCalled_ResetsCount()
    {
        var store = new MessageRetryStoreInMemory();
        store.IncrementAttempt("msg-1");
        store.Remove("msg-1");
        store.GetAttemptCount("msg-1").ShouldBe(0);
    }

    [Fact]
    public void GetAttemptCount_WhenNullOrEmpty_ReturnsZero()
    {
        var store = new MessageRetryStoreInMemory();
        store.GetAttemptCount(null!).ShouldBe(0);
        store.GetAttemptCount("").ShouldBe(0);
    }

    [Fact]
    public void IncrementAttempt_WhenNullOrEmpty_DoesNotThrow()
    {
        var store = new MessageRetryStoreInMemory();
        store.IncrementAttempt(null!);
        store.IncrementAttempt("");
    }

    [Fact]
    public void DifferentMessageIds_HaveIndependentCounts()
    {
        var store = new MessageRetryStoreInMemory();
        store.IncrementAttempt("msg-1");
        store.IncrementAttempt("msg-1");
        store.IncrementAttempt("msg-2");
        store.GetAttemptCount("msg-1").ShouldBe(2);
        store.GetAttemptCount("msg-2").ShouldBe(1);
    }
}
