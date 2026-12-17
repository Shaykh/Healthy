using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Staff.Domain.Tests;

/// <summary>Cycle de vie de la vérification d'un professionnel (§ 3 des spécifications « Comptes »), RG-010, RG-011, RG-014 et RG-015.</summary>
public sealed class ProfessionalTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);
    private static readonly string[] AllOrderDocuments = [DocumentKinds.Diploma, DocumentKinds.OrderRegistration, DocumentKinds.Identity];

    private static Professional Draft(string profession = "medecin", string? orderNumber = "CI-1234")
    {
        var professional = Professional.CreateShell("kc-1", "dr.kouassi@example.org");
        professional.UpdateProfile("Aya", "Kouassi", "female", profession, ["cardiologie"], orderNumber, null, null, Now).IsSuccess.ShouldBeTrue();
        return professional;
    }

    private static Professional Pending()
    {
        var professional = Draft();
        professional.Submit(AllOrderDocuments, requiresOrderRegistration: true, Now).IsSuccess.ShouldBeTrue();
        return professional;
    }

    [Fact]
    public void Given_NewShell_When_ProfileFirstUpdated_Then_ProfessionalIsRegisteredOnce()
    {
        var professional = Professional.CreateShell("kc-1", "dr.kouassi@example.org");

        var first = professional.UpdateProfile("Aya", "Kouassi", null, "medecin", [], "CI-1", null, null, Now);
        var second = professional.UpdateProfile("Aya", "Kouassi", null, "medecin", [], "CI-1", null, null, Now);

        first.Value.ShouldBeTrue();
        second.Value.ShouldBeFalse();
        professional.Status.ShouldBe(VerificationStatus.Draft);
        professional.RegisteredAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("female", "female")]
    [InlineData(" Male ", "male")]
    [InlineData("FEMALE", "female")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void Given_GenderOfTheClosedList_When_ProfileUpdated_Then_ItIsStoredNormalised(string? input, string? expected)
    {
        var professional = Professional.CreateShell("kc-1", "a@b.ci");

        professional.UpdateProfile("Aya", "Kouassi", input, "medecin", [], null, null, null, Now).IsSuccess.ShouldBeTrue();

        professional.Gender.ShouldBe(expected);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("femme")]
    [InlineData("f")]
    public void Given_GenderOutsideTheClosedList_When_ProfileUpdated_Then_Rejected(string gender)
    {
        var result = Professional.CreateShell("kc-1", "a@b.ci").UpdateProfile("Aya", "Kouassi", gender, "medecin", [], null, null, null, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("staff.invalid_profile");
    }

    [Fact]
    public void Given_Profile_When_ReadingDisplayName_Then_ItIsFirstNameThenLastName()
    {
        Draft().DisplayName.ShouldBe("Aya Kouassi");
    }

    [Fact]
    public void Given_ShellWithoutEmail_When_ProfileUpdatedWithEmail_Then_EmailIsLowercasedAndStored()
    {
        var professional = Professional.CreateShell("kc-1", null);

        professional.UpdateProfile("Aya", "Kouassi", null, "medecin", [], null, null, " Dr.Kouassi@Example.org ", Now);

        professional.Email.ShouldBe("dr.kouassi@example.org");
    }

    [Theory]
    [InlineData("", "Kouassi", "medecin")]
    [InlineData("Aya", " ", "medecin")]
    [InlineData("Aya", "Kouassi", "")]
    public void Given_MissingIdentity_When_ProfileUpdated_Then_Rejected(string first, string last, string profession)
    {
        var result = Professional.CreateShell("kc-1", "a@b.ci").UpdateProfile(first, last, null, profession, [], null, null, null, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("staff.invalid_profile");
    }

    [Fact]
    public void Given_AllThreeDocuments_When_Submitted_Then_StatusIsPending()
    {
        var professional = Draft();

        professional.Submit(AllOrderDocuments, true, Now).IsSuccess.ShouldBeTrue();

        professional.Status.ShouldBe(VerificationStatus.Pending);
        professional.SubmittedAt.ShouldBe(Now);
    }

    [Fact]
    public void Given_NoOrderRegistrationForOrderProfession_When_Submitted_Then_TheMissingDocumentIsNamed()
    {
        var professional = Draft();

        var result = professional.Submit([DocumentKinds.Diploma, DocumentKinds.Identity], true, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("staff.missing_document");
        result.Error.Message.ShouldContain(DocumentKinds.OrderRegistration);
        result.Error.Extensions[StaffErrors.MissingDocumentsExtension].ShouldBe(new[] { DocumentKinds.OrderRegistration });
        professional.Status.ShouldBe(VerificationStatus.Draft);
    }

    [Fact]
    public void Given_ProfessionWithoutOrder_When_SubmittedWithPracticeAuthorisation_Then_StatusIsPending()
    {
        var professional = Draft("kinesitherapeute", null);

        var result = professional.Submit([DocumentKinds.Diploma, DocumentKinds.PracticeAuthorisation, DocumentKinds.Identity], false, Now);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Given_ProfessionWithoutOrderAndNoAuthorisation_When_Submitted_Then_PracticeAuthorisationIsNamed()
    {
        var result = Draft("kinesitherapeute", null).Submit([DocumentKinds.Diploma, DocumentKinds.Identity], false, Now);

        result.Error.Code.ShouldBe("staff.missing_document");
        result.Error.Message.ShouldContain(DocumentKinds.PracticeAuthorisation);
        result.Error.Extensions[StaffErrors.MissingDocumentsExtension].ShouldBe(new[] { DocumentKinds.PracticeAuthorisation });
    }

    [Fact]
    public void Given_OrderProfessionWithoutOrderNumber_When_Submitted_Then_Rejected()
    {
        var result = Draft("medecin", null).Submit(AllOrderDocuments, true, Now);

        result.Error.Code.ShouldBe("staff.missing_order_number");
    }

    [Fact]
    public void Given_Pending_When_Verified_Then_StatusIsVerifiedWithTheVerifier()
    {
        var professional = Pending();

        professional.Verify("kc-verifier", Now).IsSuccess.ShouldBeTrue();

        professional.Status.ShouldBe(VerificationStatus.Verified);
        professional.VerifiedBy.ShouldBe("kc-verifier");
        professional.IsVerified.ShouldBeTrue();
    }

    [Fact]
    public void Given_Draft_When_Verified_Then_TransitionIsRefused()
    {
        var result = Draft().Verify("kc-verifier", Now);

        result.Error.Code.ShouldBe("staff.invalid_transition");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Given_Pending_When_RejectedWithoutReason_Then_ReasonIsRequired(string? reason)
    {
        var result = Pending().Reject(reason!, Now);

        result.Error.Code.ShouldBe("verification.reason_required");
    }

    [Fact]
    public void Given_Pending_When_Rejected_Then_ReasonIsKeptAndResubmissionIsPossible()
    {
        var professional = Pending();

        professional.Reject("Diplôme illisible", Now).IsSuccess.ShouldBeTrue();
        professional.Status.ShouldBe(VerificationStatus.Rejected);
        professional.RejectionReason.ShouldBe("Diplôme illisible");

        professional.Submit(AllOrderDocuments, true, Now.AddDays(1)).IsSuccess.ShouldBeTrue();
        professional.Status.ShouldBe(VerificationStatus.Pending);
        professional.RejectionReason.ShouldBeNull();
    }

    [Fact]
    public void Given_Verified_When_Suspended_Then_StatusIsSuspendedWithReason()
    {
        var professional = Pending();
        professional.Verify("kc-verifier", Now);

        professional.Suspend("Plainte", Now.AddDays(10), Now).IsSuccess.ShouldBeTrue();

        professional.Status.ShouldBe(VerificationStatus.Suspended);
        professional.SuspensionReason.ShouldBe("Plainte");
        professional.SuspendedUntil.ShouldBe(Now.AddDays(10));
    }

    [Fact]
    public void Given_Verified_When_SuspendedWithoutReason_Then_ReasonIsRequired()
    {
        var professional = Pending();
        professional.Verify("kc-verifier", Now);

        professional.Suspend(" ", null, Now).Error.Code.ShouldBe("verification.reason_required");
    }

    [Fact]
    public void Given_Pending_When_Suspended_Then_TransitionIsRefused() =>
        Pending().Suspend("x", null, Now).Error.Code.ShouldBe("staff.invalid_transition");

    [Fact]
    public void Given_Suspended_When_Verified_Then_SuspensionIsLifted()
    {
        var professional = Pending();
        professional.Verify("kc-verifier", Now);
        professional.Suspend("Plainte", null, Now);

        professional.Verify("kc-verifier", Now.AddDays(2)).IsSuccess.ShouldBeTrue();

        professional.Status.ShouldBe(VerificationStatus.Verified);
        professional.SuspensionReason.ShouldBeNull();
    }

    [Theory]
    [InlineData(VerificationStatus.Pending)]
    [InlineData(VerificationStatus.Verified)]
    public void Given_PendingOrVerified_When_ProfessionChanges_Then_StatusFallsBackToDraft(VerificationStatus status)
    {
        var professional = Pending();
        if (status == VerificationStatus.Verified)
            professional.Verify("kc-verifier", Now);

        professional.UpdateProfile("Aya", "Kouassi", null, "pharmacien", ["cardiologie"], "CI-1234", null, null, Now);

        professional.Status.ShouldBe(VerificationStatus.Draft);
    }

    [Fact]
    public void Given_Verified_When_OrderNumberChanges_Then_StatusFallsBackToDraft()
    {
        var professional = Pending();
        professional.Verify("kc-verifier", Now);

        professional.UpdateProfile("Aya", "Kouassi", null, "medecin", ["cardiologie"], "CI-9999", null, null, Now);

        professional.Status.ShouldBe(VerificationStatus.Draft);
    }

    [Fact]
    public void Given_Verified_When_BioChanges_Then_StatusIsKept()
    {
        var professional = Pending();
        professional.Verify("kc-verifier", Now);

        professional.UpdateProfile("Aya", "Kouassi", null, "medecin", ["cardiologie", "pediatrie"], "CI-1234", "Nouvelle bio", null, Now);

        professional.Status.ShouldBe(VerificationStatus.Verified);
        professional.Bio.ShouldBe("Nouvelle bio");
        professional.SpecialtyCodes.ShouldBe(["cardiologie", "pediatrie"]);
    }

    [Fact]
    public void Given_Rejected_When_ProfileCorrected_Then_StatusStaysRejectedUntilResubmission()
    {
        var professional = Pending();
        professional.Reject("Pièce illisible", Now);

        professional.UpdateProfile("Aya", "Kouassi", null, "medecin", ["cardiologie"], "CI-1234", "bio", null, Now);

        professional.Status.ShouldBe(VerificationStatus.Rejected);
    }
}
