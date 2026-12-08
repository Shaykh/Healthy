using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>Le stockage des jetons est une interface de Core : le contrat est vérifié sur l'implémentation en mémoire utilisée par les tests.</summary>
public class TokenStorageContractTests
{
    [Fact]
    public async Task Given_SavedSession_When_Loaded_Then_SameSessionReturned()
    {
        ISecureTokenStore store = new InMemoryTokenStore();
        var session = new StoredSession("refresh", new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero));

        await store.SaveAsync(session);

        (await store.LoadAsync()).ShouldBe(session);
    }

    [Fact]
    public async Task Given_SavedSession_When_Cleared_Then_NothingLoaded()
    {
        ISecureTokenStore store = new InMemoryTokenStore();
        await store.SaveAsync(new StoredSession("refresh", DateTimeOffset.UtcNow));

        await store.ClearAsync();

        (await store.LoadAsync()).ShouldBeNull();
    }

    [Fact]
    public void Given_StoredSession_When_Serialized_Then_RoundTripsWithoutLoss()
    {
        var session = new StoredSession("refresh", new DateTimeOffset(2026, 12, 7, 10, 30, 0, TimeSpan.Zero));

        var json = StoredSessionSerializer.Serialize(session);

        StoredSessionSerializer.Deserialize(json).ShouldBe(session);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    public void Given_CorruptedPayload_When_Deserialized_Then_NullSoThatTheUserSignsInAgain(string json)
    {
        StoredSessionSerializer.Deserialize(json).ShouldBeNull();
    }
}
