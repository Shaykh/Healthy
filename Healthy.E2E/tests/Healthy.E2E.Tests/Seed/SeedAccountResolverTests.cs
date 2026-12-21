using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Logique de décision du jeu face à un état partiel (Keycloak réinitialisé, doublons) : sans Docker, avec une doublure de la passerelle d'accès aux comptes.</summary>
public sealed class SeedAccountResolverTests
{
    private static readonly SeedProfessional Professional = RecetteDataSet.Professionals.First();

    [Fact]
    public async Task Given_NoProfileAndNoKeycloakAccount_When_Ensuring_Then_TheKeycloakAccountIsCreatedOnce()
    {
        var gateway = new FakeGateway();

        await new SeedAccountResolver(gateway).EnsureAsync(Professional);

        gateway.Created.Count.ShouldBe(1);
        gateway.Created[0].Email.ShouldBe(Professional.Email);
    }

    [Fact]
    public async Task Given_ProfileAndKeycloakAccount_When_Ensuring_Then_NothingIsCreated()
    {
        var gateway = new FakeGateway { Profiles = [new ExistingProfessional(Guid.NewGuid(), Professional.Email)], KeycloakUser = true };

        await new SeedAccountResolver(gateway).EnsureAsync(Professional);

        gateway.Created.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ProfileButKeycloakWasReset_When_Ensuring_Then_ItStopsWithTheResetMessageAndCreatesNothing()
    {
        var gateway = new FakeGateway { Profiles = [new ExistingProfessional(Guid.NewGuid(), Professional.Email)], KeycloakUser = false };

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => new SeedAccountResolver(gateway).EnsureAsync(Professional));

        failure.Message.ShouldContain("Keycloak account is missing");
        failure.Message.ShouldContain("docs/RUNBOOKS.md");
        gateway.Created.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_DuplicateProfiles_When_Ensuring_Then_ItStopsWithoutCreatingAnything()
    {
        var gateway = new FakeGateway
        {
            Profiles = [new ExistingProfessional(Guid.NewGuid(), Professional.Email), new ExistingProfessional(Guid.NewGuid(), Professional.Email)],
            KeycloakUser = true
        };

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => new SeedAccountResolver(gateway).EnsureAsync(Professional));

        failure.Message.ShouldContain("duplicates");
        gateway.Created.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AKeycloakAccountWithoutProfile_When_Ensuring_Then_NoAccountIsCreated()
    {
        var gateway = new FakeGateway { KeycloakUser = true };

        await new SeedAccountResolver(gateway).EnsureAsync(Professional);

        gateway.Created.ShouldBeEmpty();
    }

    private sealed class FakeGateway : ISeedAccountGateway
    {
        public IReadOnlyList<ExistingProfessional> Profiles { get; init; } = [];

        public bool KeycloakUser { get; init; }

        public List<SeedProfessional> Created { get; } = [];

        public Task<IReadOnlyList<ExistingProfessional>> FindProfessionalsByEmailAsync(string email) => Task.FromResult(Profiles);

        public Task<bool> KeycloakUserExistsAsync(string email) => Task.FromResult(KeycloakUser);

        public Task CreateKeycloakUserAsync(SeedProfessional professional)
        {
            Created.Add(professional);
            return Task.CompletedTask;
        }
    }
}
