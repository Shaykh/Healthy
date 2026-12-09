using Healthy.Directory.Domain;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Cycle de vie d'un établissement (spécifications « Comptes » § 3, RG-012 à RG-015).</summary>
public sealed class EstablishmentTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private static Establishment NewDraft() =>
        Establishment.Create("Clinique Sainte-Marie", "clinic", "CI-ABJ-2026-001", "+2250700000000", "kc-user-1").Value;

    private static Establishment NewPending()
    {
        var establishment = NewDraft();
        establishment.Submit(hasCompleteSite: true, hasAuthorisation: true, Now).IsSuccess.ShouldBeTrue();
        return establishment;
    }

    private static Establishment NewVerified()
    {
        var establishment = NewPending();
        establishment.Verify(Now).IsSuccess.ShouldBeTrue();
        return establishment;
    }

    [Fact]
    public void Given_ValidInput_When_Creating_Then_TheEstablishmentIsADraft()
    {
        var result = Establishment.Create("  Clinique  ", "clinic", null, " ", "kc-user-1");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(EstablishmentStatus.Draft);
        result.Value.Name.ShouldBe("Clinique");
        result.Value.Phone.ShouldBeNull();
    }

    [Fact]
    public void Given_EmptyName_When_Creating_Then_TheNameIsRejected()
    {
        Establishment.Create(" ", "clinic", null, null, "kc-user-1").Error.Code.ShouldBe("directory.invalid_name");
    }

    [Fact]
    public void Given_UnknownKind_When_Creating_Then_TheKindIsRejected()
    {
        Establishment.Create("X", "spa", null, null, "kc-user-1").Error.Code.ShouldBe("directory.invalid_kind");
    }

    [Fact]
    public void Given_DraftWithoutCompleteSite_When_Submitting_Then_MissingSite()
    {
        var result = NewDraft().Submit(hasCompleteSite: false, hasAuthorisation: true, Now);

        result.Error.Code.ShouldBe("directory.missing_site");
    }

    [Fact]
    public void Given_DraftWithoutAuthorisation_When_Submitting_Then_MissingAuthorisation()
    {
        var result = NewDraft().Submit(hasCompleteSite: true, hasAuthorisation: false, Now);

        result.Error.Code.ShouldBe("directory.missing_authorisation");
    }

    [Fact]
    public void Given_CompleteDraft_When_Submitting_Then_ItIsPendingVerification()
    {
        var establishment = NewPending();

        establishment.Status.ShouldBe(EstablishmentStatus.PendingVerification);
        establishment.SubmittedAt.ShouldBe(Now);
    }

    [Fact]
    public void Given_PendingEstablishment_When_Submitting_Again_Then_TheTransitionIsInvalid()
    {
        var result = NewPending().Submit(true, true, Now);

        result.Error.Code.ShouldBe("directory.invalid_transition");
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public void Given_PendingEstablishment_When_Verified_Then_ItIsVerifiedButNotPublished()
    {
        var establishment = NewPending();

        establishment.Verify(Now).IsSuccess.ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.Verified);
        establishment.PublicationBlockers(0).ShouldBe([PublicationBlocker.NoVerifiedPractitioner]);
    }

    [Fact]
    public void Given_DraftEstablishment_When_Verified_Then_TheTransitionIsInvalid()
    {
        NewDraft().Verify(Now).Error.Code.ShouldBe("directory.invalid_transition");
    }

    [Fact]
    public void Given_PendingEstablishment_When_RejectedWithoutReason_Then_TheReasonIsRequired()
    {
        NewPending().Reject(" ", Now).Error.Code.ShouldBe("verification.reason_required");
    }

    [Fact]
    public void Given_RejectedEstablishment_When_Corrected_Then_ItCanBeSubmittedAgain()
    {
        var establishment = NewPending();
        establishment.Reject("Authorisation illegible", Now).IsSuccess.ShouldBeTrue();
        establishment.Status.ShouldBe(EstablishmentStatus.Rejected);

        establishment.Update("Clinique Sainte-Marie", "clinic", null, null).IsSuccess.ShouldBeTrue();
        establishment.Submit(true, true, Now.AddDays(1)).IsSuccess.ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.PendingVerification);
        establishment.RejectionReason.ShouldBeNull();
    }

    [Fact]
    public void Given_VerifiedEstablishment_When_AVerifiedPractitionerJoins_Then_ItIsPublished()
    {
        var establishment = NewVerified();

        establishment.RefreshPublication(1).ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.Published);
        establishment.PublicationBlockers(1).ShouldBeEmpty();
    }

    [Fact]
    public void Given_PublishedEstablishment_When_NoVerifiedPractitionerRemains_Then_ItFallsBackToVerified()
    {
        var establishment = NewVerified();
        establishment.RefreshPublication(2);

        establishment.RefreshPublication(0).ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.Verified);
    }

    [Fact]
    public void Given_PublishedEstablishment_When_PractitionersUnchanged_Then_RefreshChangesNothing()
    {
        var establishment = NewVerified();
        establishment.RefreshPublication(1);

        establishment.RefreshPublication(3).ShouldBeFalse();
        establishment.Status.ShouldBe(EstablishmentStatus.Published);
    }

    [Theory]
    [InlineData(EstablishmentStatus.Draft)]
    [InlineData(EstablishmentStatus.Suspended)]
    public void Given_AnEstablishmentNotYetPublishable_When_Refreshing_Then_StatusIsUnchanged(EstablishmentStatus status)
    {
        var establishment = NewDraft();
        if (status == EstablishmentStatus.Suspended)
        {
            establishment = NewVerified();
            establishment.Suspend("Controle sanitaire", null, Now).IsSuccess.ShouldBeTrue();
        }

        establishment.RefreshPublication(5).ShouldBeFalse();
        establishment.Status.ShouldBe(status);
    }

    [Fact]
    public void Given_PublishedEstablishment_When_Suspended_Then_TheReasonAndEndAreKept()
    {
        var establishment = NewVerified();
        establishment.RefreshPublication(1);
        var until = Now.AddDays(10);

        establishment.Suspend("Controle sanitaire", until, Now).IsSuccess.ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.Suspended);
        establishment.SuspensionReason.ShouldBe("Controle sanitaire");
        establishment.SuspendedUntil.ShouldBe(until);
    }

    [Fact]
    public void Given_VerifiedEstablishment_When_SuspendedWithoutReason_Then_TheReasonIsRequired()
    {
        NewVerified().Suspend("", null, Now).Error.Code.ShouldBe("verification.reason_required");
    }

    [Fact]
    public void Given_DraftEstablishment_When_Suspended_Then_TheTransitionIsInvalid()
    {
        NewDraft().Suspend("x", null, Now).Error.Code.ShouldBe("directory.invalid_transition");
    }

    [Fact]
    public void Given_SuspendedEstablishment_When_Verified_Then_TheSuspensionIsLifted()
    {
        var establishment = NewVerified();
        establishment.Suspend("Controle sanitaire", Now.AddDays(3), Now);

        establishment.Verify(Now.AddDays(1)).IsSuccess.ShouldBeTrue();

        establishment.Status.ShouldBe(EstablishmentStatus.Verified);
        establishment.SuspensionReason.ShouldBeNull();
        establishment.SuspendedUntil.ShouldBeNull();
    }

    [Fact]
    public void Given_PendingEstablishment_When_Updated_Then_TheTransitionIsInvalid()
    {
        NewPending().Update("Autre", "clinic", null, null).Error.Code.ShouldBe("directory.invalid_transition");
    }
}
