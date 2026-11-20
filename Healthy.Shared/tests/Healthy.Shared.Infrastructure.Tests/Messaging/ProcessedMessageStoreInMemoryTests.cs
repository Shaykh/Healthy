using Healthy.Shared.Infrastructure.Messaging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

public sealed class ProcessedMessageStoreInMemoryTests
{
    [Fact]
    public async Task Given_NeverMarked_When_CheckingHasBeenProcessed_Then_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.HasBeenProcessedAsync("msg-1")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_MarkedProcessed_When_CheckingHasBeenProcessed_Then_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        await store.MarkProcessedAsync("msg-1");
        (await store.HasBeenProcessedAsync("msg-1")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NullOrEmptyMessageId_When_CheckingHasBeenProcessed_Then_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.HasBeenProcessedAsync(null!)).ShouldBeFalse();
        (await store.HasBeenProcessedAsync("")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NullOrEmptyMessageId_When_MarkingProcessed_Then_DoesNotThrow()
    {
        var store = new ProcessedMessageStoreInMemory();
        await store.MarkProcessedAsync(null!);
        await store.MarkProcessedAsync("");
        (await store.HasBeenProcessedAsync("")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_DifferentMessageId_When_CheckingHasBeenProcessed_Then_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        await store.MarkProcessedAsync("msg-1");
        (await store.HasBeenProcessedAsync("msg-2")).ShouldBeFalse();
        (await store.HasBeenProcessedAsync("msg-1")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_FirstTime_When_TryClaim_Then_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.TryClaimAsync("msg-1")).ShouldBeTrue();
        (await store.HasBeenProcessedAsync("msg-1")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AlreadyClaimed_When_TryClaim_Then_ReturnsFalse()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.TryClaimAsync("msg-1")).ShouldBeTrue();
        (await store.TryClaimAsync("msg-1")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ClaimRemoved_When_TryClaimAgain_Then_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.TryClaimAsync("msg-1")).ShouldBeTrue();
        await store.RemoveClaimAsync("msg-1");
        (await store.HasBeenProcessedAsync("msg-1")).ShouldBeFalse();
        (await store.TryClaimAsync("msg-1")).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ExpiredClaim_When_TryClaim_Then_ReturnsTrue()
    {
        var store = new ProcessedMessageStoreInMemory();
        (await store.TryClaimAsync("msg-1", TimeSpan.FromMilliseconds(1))).ShouldBeTrue();
        await Task.Delay(50);

        (await store.TryClaimAsync("msg-1")).ShouldBeTrue("an expired claim can be taken over");
        (await store.TryClaimAsync("msg-1")).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ConcurrentClaims_When_TryClaim_Then_ExactlyOneSucceeds()
    {
        var store = new ProcessedMessageStoreInMemory();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() => store.TryClaimAsync("msg-1"))));

        results.Count(claimed => claimed).ShouldBe(1);
    }
}
