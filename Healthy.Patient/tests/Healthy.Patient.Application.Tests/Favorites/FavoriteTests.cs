using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddFavorite;
using Healthy.Patient.Application.Commands.RemoveFavorite;
using Healthy.Patient.Application.Deletion;
using Healthy.Patient.Application.IntegrationEvents;
using Healthy.Patient.Application.Queries.ListMyFavorites;
using Healthy.Patient.Application.Tests.Accounts;
using Healthy.Patient.Domain.Favorites;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Favorites;

/// <summary>Favoris (D8, RG-028) sur dépôts mémoire : limite, doublon, disponibilité, isolation entre patients, projection <c>directory_listings</c>.</summary>
public sealed class FavoriteTests
{
    private readonly AccountWorld _w = new();
    private readonly InMemoryFavoriteRepository _favorites = new();

    private AddFavoriteCommandHandler Add() => new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _favorites, _w.Context, _w.Time);

    private RemoveFavoriteCommandHandler Remove() => new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _favorites, _w.Context, _w.UnitOfWork);

    private ListMyFavoritesQueryHandler List() => new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _favorites, _w.Context);

    private DirectoryListingChangedIntegrationEventHandler Consumer() => new(_favorites, _w.UnitOfWork, NullLogger<DirectoryListingChangedIntegrationEventHandler>.Instance);

    private Domain.Aggregates.Patient SignIn(string subject = "kc-1", string phone = AccountWorld.Phone)
    {
        var account = _w.AddAccount(subject, phone);
        _w.SignIn(subject, account.Id);
        return account;
    }

    private DirectoryListing Publish(string kind = "professional", string name = "Dr Kouassi", bool published = true)
    {
        var listing = DirectoryListing.Create(kind, Guid.NewGuid(), name, published, AccountWorld.Now.UtcDateTime);
        _favorites.Listings.Add(listing);
        return listing;
    }

    [Fact]
    public async Task Given_PublishedProfessional_When_Adding_Then_TheFavoriteIsStoredUnderThePatientContext()
    {
        var patient = SignIn();
        var listing = Publish();

        var result = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.DisplayName.ShouldBe("Dr Kouassi");
        result.Value.Available.ShouldBeTrue();
        _favorites.Favorites.ShouldHaveSingleItem().PatientId.ShouldBe(patient.Id);
        _w.Context.PatientContexts.ShouldContain(patient.Id);
    }

    [Fact]
    public async Task Given_ExistingFavorite_When_AddingTheSameTarget_Then_Conflict()
    {
        SignIn();
        var listing = Publish();
        await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        var again = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        again.Error.Code.ShouldBe("patient.favorite_already_exists");
        _favorites.Favorites.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_FiftyFavorites_When_AddingTheFiftyFirst_Then_LimitReached()
    {
        SignIn();
        for (var i = 0; i < 50; i++)
        {
            var listing = Publish(name: $"Dr {i}");
            (await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        }

        var extra = Publish();
        var result = await Add().HandleAsync(new AddFavoriteCommand(extra.TargetId, "professional"), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.favorite_limit_reached");
        _favorites.Favorites.Count.ShouldBe(50);
    }

    [Fact]
    public async Task Given_UniqueViolationOnSave_When_AddingAFavorite_Then_409AlreadyExists()
    {
        SignIn();
        var listing = Publish();
        _favorites.ForcedOutcome = Domain.Repositories.FavoriteAddOutcome.AlreadyExists;

        var result = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("patient.favorite_already_exists");
    }

    [Fact]
    public async Task Given_LimitReachedUnderLockAfterTheChecks_When_AddingAFavorite_Then_409LimitReached()
    {
        SignIn();
        var listing = Publish();
        _favorites.ForcedOutcome = Domain.Repositories.FavoriteAddOutcome.LimitReached;

        var result = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("patient.favorite_limit_reached");
    }

    [Fact]
    public async Task Given_TargetUnknownToTheDirectory_When_Adding_Then_NotFound()
    {
        SignIn();

        var result = await Add().HandleAsync(new AddFavoriteCommand(Guid.NewGuid(), "professional"), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_UnpublishedTarget_When_Adding_Then_NotFound()
    {
        SignIn();
        var listing = Publish(published: false);

        var result = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_KindOfAnotherTarget_When_Adding_Then_NotFound()
    {
        SignIn();
        var listing = Publish("establishment", "Clinique");

        var result = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.not_found");
    }

    [Fact]
    public async Task Given_UnknownKind_When_Adding_Then_Validation()
    {
        SignIn();

        var result = await Add().HandleAsync(new AddFavoriteCommand(Guid.NewGuid(), "pharmacy"), CancellationToken.None);

        result.Error.Code.ShouldBe("common.validation");
    }

    [Fact]
    public async Task Given_NoProfile_When_Adding_Then_ProfileNotFound()
    {
        _w.SignIn("kc-x");

        var result = await Add().HandleAsync(new AddFavoriteCommand(Guid.NewGuid(), "professional"), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.profile_not_found");
    }

    [Fact]
    public async Task Given_FavoriteWhoseListingIsUnpublished_When_Listing_Then_ItIsReturnedUnavailable()
    {
        SignIn();
        var listing = Publish();
        await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        await Consumer().HandleAsync(Event(listing, "Dr Kouassi", published: false, at: AccountWorld.Now.UtcDateTime.AddHours(1)), CancellationToken.None);
        var favorites = (await List().HandleAsync(new ListMyFavoritesQuery(), CancellationToken.None)).Value;

        var favorite = favorites.ShouldHaveSingleItem();
        favorite.Available.ShouldBeFalse();
        favorite.DisplayName.ShouldBe("Dr Kouassi");
    }

    [Fact]
    public async Task Given_ListingRenamed_When_Listing_Then_TheNewNameIsReturned()
    {
        SignIn();
        var listing = Publish();
        await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        await Consumer().HandleAsync(Event(listing, "Dr Kouassi Yao", published: true, at: AccountWorld.Now.UtcDateTime.AddHours(1)), CancellationToken.None);

        (await List().HandleAsync(new ListMyFavoritesQuery(), CancellationToken.None)).Value.Single().DisplayName.ShouldBe("Dr Kouassi Yao");
    }

    [Fact]
    public async Task Given_NoFavorite_When_Listing_Then_EmptyList()
    {
        SignIn();

        (await List().HandleAsync(new ListMyFavoritesQuery(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoProfile_When_Listing_Then_EmptyList()
    {
        _w.SignIn("kc-x");

        (await List().HandleAsync(new ListMyFavoritesQuery(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoPatients_When_EachListsAndRemoves_Then_NobodySeesOrRemovesTheOthersFavorites()
    {
        var a = SignIn("kc-a", "+2250700000001");
        var listing = Publish();
        var added = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);
        var b = _w.AddAccount("kc-b", "+2250700000002");
        _w.SignIn("kc-b", b.Id);

        (await List().HandleAsync(new ListMyFavoritesQuery(), CancellationToken.None)).Value.ShouldBeEmpty();
        var removal = await Remove().HandleAsync(new RemoveFavoriteCommand(added.Value.Id), CancellationToken.None);

        removal.Error.Code.ShouldBe("patient.favorite_not_found");
        _favorites.Favorites.Single().PatientId.ShouldBe(a.Id);
    }

    [Fact]
    public async Task Given_Favorite_When_Removing_Then_ItIsGone()
    {
        SignIn();
        var listing = Publish();
        var added = await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);

        var result = await Remove().HandleAsync(new RemoveFavoriteCommand(added.Value.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _favorites.Favorites.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NewListingEvent_When_Consumed_Then_ListingIsCreatedAndAReplayIsHarmless()
    {
        var id = Guid.NewGuid();
        var evt = new DirectoryListingChangedIntegrationEvent { Kind = "establishment", TargetId = id, DisplayName = "Clinique", Published = true, OccurredOn = AccountWorld.Now.UtcDateTime };

        await Consumer().HandleAsync(evt, CancellationToken.None);
        await Consumer().HandleAsync(evt, CancellationToken.None);

        var listing = _favorites.Listings.ShouldHaveSingleItem();
        listing.TargetId.ShouldBe(id);
        listing.DisplayName.ShouldBe("Clinique");
    }

    [Fact]
    public async Task Given_OutOfOrderEvents_When_Consumed_Then_TheNewestWins()
    {
        var id = Guid.NewGuid();
        var newer = new DirectoryListingChangedIntegrationEvent { Kind = "professional", TargetId = id, DisplayName = "Dr New", Published = false, OccurredOn = AccountWorld.Now.UtcDateTime.AddHours(2) };
        var older = new DirectoryListingChangedIntegrationEvent { Kind = "professional", TargetId = id, DisplayName = "Dr Old", Published = true, OccurredOn = AccountWorld.Now.UtcDateTime };

        await Consumer().HandleAsync(newer, CancellationToken.None);
        await Consumer().HandleAsync(older, CancellationToken.None);

        var listing = _favorites.Listings.Single();
        listing.DisplayName.ShouldBe("Dr New");
        listing.Published.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_EventWithUnknownKind_When_Consumed_Then_PermanentFailure()
    {
        var evt = new DirectoryListingChangedIntegrationEvent { Kind = "pharmacy", TargetId = Guid.NewGuid(), DisplayName = "X", Published = true, OccurredOn = AccountWorld.Now.UtcDateTime };

        await Should.ThrowAsync<Healthy.Shared.Application.Common.PermanentIntegrationEventException>(() => Consumer().HandleAsync(evt, CancellationToken.None));
    }

    [Fact]
    public async Task Given_AccountDueForDeletion_When_Processed_Then_FavoritesAreDeleted()
    {
        var account = SignIn();
        var listing = Publish();
        await Add().HandleAsync(new AddFavoriteCommand(listing.TargetId, "professional"), CancellationToken.None);
        var other = _w.AddAccount("kc-b", "+2250700000002");
        _favorites.Favorites.Add(Favorite.Create(other.Id, "professional", listing.TargetId, AccountWorld.Now.UtcDateTime).Value);

        var processor = new AccountDeletionProcessor(
            new DueNow(), _w.Repository, _w.Outbox, _w.UnitOfWork, _w.Time, NullLogger<AccountDeletionProcessor>.Instance, _favorites);
        (await processor.ProcessAsync(account.Id, CancellationToken.None)).ShouldBeTrue();

        _favorites.Favorites.ShouldHaveSingleItem().PatientId.ShouldBe(other.Id);
    }

    private static DirectoryListingChangedIntegrationEvent Event(DirectoryListing listing, string name, bool published, DateTime at) =>
        new() { Kind = listing.TargetKind, TargetId = listing.TargetId, DisplayName = name, Published = published, OccurredOn = at };

    private sealed class DueNow : Healthy.Patient.Application.Abstractions.IDueAccountDeletions
    {
        public Task<IReadOnlyList<Guid>> ListDueAsync(DateTime now, int batchSize, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<bool> TryProcessAsync(Guid patientId, DateTime now, Func<CancellationToken, Task> work, CancellationToken cancellationToken) =>
            work(cancellationToken).ContinueWith(_ => true, cancellationToken);
    }
}
