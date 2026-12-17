using Healthy.Patient.Domain.Favorites;
using Shouldly;

namespace Healthy.Patient.Domain.Tests;

/// <summary>Favori (D8, RG-028) et projection <c>directory_listings</c> : règles du domaine.</summary>
public sealed class FavoriteTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("professional")]
    [InlineData("establishment")]
    public void Given_KnownKind_When_Creating_Then_TheFavoriteIsCreated(string kind)
    {
        var patient = Guid.NewGuid();
        var target = Guid.NewGuid();

        var result = Favorite.Create(patient, kind, target, Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(patient);
        result.Value.TargetId.ShouldBe(target);
        result.Value.TargetKind.ShouldBe(kind);
        result.Value.CreatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("pharmacy")]
    [InlineData("Professional")]
    public void Given_UnknownKind_When_Creating_Then_ValidationError(string kind)
    {
        var result = Favorite.Create(Guid.NewGuid(), kind, Guid.NewGuid(), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("common.validation");
    }

    [Fact]
    public void Given_EmptyTarget_When_Creating_Then_ValidationError()
    {
        Favorite.Create(Guid.NewGuid(), "professional", Guid.Empty, Now).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Given_Listing_When_ApplyingANewerEvent_Then_NameAndPublicationChange()
    {
        var listing = DirectoryListing.Create("professional", Guid.NewGuid(), "Dr A", true, Now);

        var changed = listing.Apply("Dr B", false, Now.AddMinutes(1));

        changed.ShouldBeTrue();
        listing.DisplayName.ShouldBe("Dr B");
        listing.Published.ShouldBeFalse();
    }

    [Fact]
    public void Given_Listing_When_ApplyingAnOlderEvent_Then_NothingChanges()
    {
        var listing = DirectoryListing.Create("professional", Guid.NewGuid(), "Dr A", true, Now);

        var changed = listing.Apply("Old", false, Now.AddMinutes(-5));

        changed.ShouldBeFalse();
        listing.DisplayName.ShouldBe("Dr A");
        listing.Published.ShouldBeTrue();
    }
}
