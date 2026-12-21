using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Attente de l'état final complet des projections : horloge et attente simulées, sans Docker.</summary>
public sealed class SeedWaitTests
{
    /// <summary>Horloge simulée : chaque attente avance le temps du délai demandé.</summary>
    private sealed class FakeClock
    {
        public DateTime Now { get; private set; } = new(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);

        public Task Delay(TimeSpan span)
        {
            Now += span;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Given_TheSuspendedProfessionalDisappearsLate_When_WaitingForTheFinalState_Then_ItDoesNotStopAtThePartialState()
    {
        // Lectures successives : un seul pédiatre, puis deux pédiatres avec le suspendu encore présent (état partiel du défaut constaté), puis l'état final.
        var reads = new Queue<string[]>(
        [
            ["Aya Konaté"],
            ["Aya Konaté", "Awa Coulibaly", "Estelle Boni"],
            ["Aya Konaté", "Awa Coulibaly", "Estelle Boni"],
            ["Aya Konaté", "Awa Coulibaly"]
        ]);
        var clock = new FakeClock();

        var final = await SeedWait.UntilAsync(
            "both paediatricians present and the suspended one absent",
            () => Task.FromResult(reads.Dequeue()),
            names => names.Contains("Aya Konaté") && names.Contains("Awa Coulibaly") && !names.Contains("Estelle Boni"),
            names => string.Join(", ", names),
            delay: clock.Delay,
            utcNow: () => clock.Now);

        final.ShouldBe(["Aya Konaté", "Awa Coulibaly"]);
        reads.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Given_TheFinalStateNeverArrives_When_Waiting_Then_ATimeoutNamesTheExpectedAndTheLastObservedState()
    {
        var clock = new FakeClock();

        var failure = await Should.ThrowAsync<TimeoutException>(() => SeedWait.UntilAsync(
            "the suspended professional absent",
            () => Task.FromResult(new[] { "Estelle Boni" }),
            names => !names.Contains("Estelle Boni"),
            names => string.Join(", ", names),
            timeout: TimeSpan.FromSeconds(10),
            interval: TimeSpan.FromSeconds(2),
            delay: clock.Delay,
            utcNow: () => clock.Now));

        failure.Message.ShouldContain("the suspended professional absent");
        failure.Message.ShouldContain("Last observed state: Estelle Boni");
        failure.Message.ShouldContain("10 s");
    }

    [Fact]
    public async Task Given_TheFinalStateIsImmediate_When_Waiting_Then_ItReturnsWithoutWaiting()
    {
        var waited = false;

        var state = await SeedWait.UntilAsync("ready", () => Task.FromResult(1), value => value == 1, value => value.ToString(), delay: _ =>
        {
            waited = true;
            return Task.CompletedTask;
        });

        state.ShouldBe(1);
        waited.ShouldBeFalse();
    }
}
