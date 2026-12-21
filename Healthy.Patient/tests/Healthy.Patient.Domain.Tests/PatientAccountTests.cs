using Healthy.Patient.Domain.Accounts;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;
using PatientDetails = Healthy.Patient.Domain.Aggregates.PatientDetails;

namespace Healthy.Patient.Domain.Tests;

/// <summary>Règles du compte patient (itération 13, D6) : RG-001, RG-003, RG-005, RG-006, RG-007.</summary>
public class PatientAccountTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
    private const string Phone = "+2250700000001";

    private static PatientDetails Adult(string? gender = "female") => new("Awa", "Kone", new DateOnly(1990, 5, 12), gender);

    [Fact]
    public void Given_AdultDetails_When_Registering_Then_PatientIsActiveWithPhoneOfTheAccount()
    {
        var result = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.KeycloakUserId.ShouldBe("kc-1");
        result.Value.PhoneNumber.ShouldBe(Phone);
        result.Value.Status.ShouldBe(PatientStatus.Active);
        result.Value.MissingFields().ShouldBeEmpty();
    }

    [Fact]
    public void Given_Seventeen_When_Registering_Then_Underage()
    {
        var details = Adult() with { DateOfBirth = new DateOnly(2009, 12, 15) };

        var result = PatientAggregate.Register("kc-1", Phone, details, "PAT-2026-00001", Today, Now);

        result.Error.Code.ShouldBe("patient.underage");
    }

    [Fact]
    public void Given_ExactlyEighteenToday_When_Registering_Then_Accepted()
    {
        var details = Adult() with { DateOfBirth = new DateOnly(2008, 12, 14) };

        PatientAggregate.Register("kc-1", Phone, details, "PAT-2026-00001", Today, Now).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("0700000001")]
    [InlineData("+22507000000")]
    [InlineData("+33612345678")]
    [InlineData("")]
    public void Given_InvalidPhone_When_Registering_Then_Refused(string phone)
    {
        var result = PatientAggregate.Register("kc-1", phone, Adult(), "PAT-2026-00001", Today, Now);

        result.Error.Code.ShouldBe("patient.invalid_phone");
    }

    [Fact]
    public void Given_NoGender_When_ReadingMissingFields_Then_GenderIsListed()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(gender: null), "PAT-2026-00001", Today, Now).Value;

        patient.MissingFields().ShouldBe(["gender"]);
    }

    [Fact]
    public void Given_Minor_When_CreatingDependent_Then_AcceptedWithoutAccountNorPhone()
    {
        var details = new PatientDetails("Moussa", "Kone", new DateOnly(2018, 3, 1), "male");

        var dependent = PatientAggregate.CreateDependent(details, "PAT-2026-00002", Now).Value;

        dependent.KeycloakUserId.ShouldBeNull();
        dependent.PhoneNumber.ShouldBeNull();
        dependent.IsMinor(Today).ShouldBeTrue();
    }

    [Fact]
    public void Given_ChangedGenderAndAddress_When_UpdatingProfile_Then_OnlyFieldNamesAreReturned()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        var changed = patient.UpdateProfile(Adult("male") with { Address = "Cocody" }, requireAdult: true, Today);

        changed.Value.ShouldBe(["gender", "address"]);
    }

    [Fact]
    public void Given_SameValues_When_UpdatingProfile_Then_NoFieldChanged()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        patient.UpdateProfile(Adult(), requireAdult: true, Today).Value.ShouldBeEmpty();
    }

    [Fact]
    public void Given_ActiveAccount_When_RequestingDeletion_Then_PendingWithEffectThirtyDaysLater()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        patient.RequestDeletion(Now).IsSuccess.ShouldBeTrue();

        patient.Status.ShouldBe(PatientStatus.DeletionPending);
        patient.DeletionEffectiveAt.ShouldBe(Now.AddDays(30));
    }

    [Fact]
    public void Given_PendingDeletion_When_RequestingAgain_Then_AlreadyRequested()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;
        patient.RequestDeletion(Now);

        patient.RequestDeletion(Now).Error.Code.ShouldBe("patient.deletion_already_requested");
    }

    [Fact]
    public void Given_PendingDeletion_When_Cancelling_Then_ActiveAgain()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;
        patient.RequestDeletion(Now);

        patient.CancelDeletion(Now.AddDays(1));

        patient.Status.ShouldBe(PatientStatus.Active);
        patient.DeletionEffectiveAt.ShouldBeNull();
        patient.DeletionCancelledAt.ShouldBe(Now.AddDays(1));
    }

    [Fact]
    public void Given_ActivePatientNeverCancelled_When_CancellingDeletion_Then_CancellationDateStaysNull()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        patient.DeletionCancelledAt.ShouldBeNull();
        patient.CancelDeletion(Now.AddDays(1));

        patient.DeletionCancelledAt.ShouldBeNull();
    }

    [Fact]
    public void Given_CancelledThenRequestedAgain_When_Cancelling_Then_TheLastCancellationDateIsKept()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;
        patient.RequestDeletion(Now);
        patient.CancelDeletion(Now.AddDays(1));
        patient.RequestDeletion(Now.AddDays(2));
        patient.DeletionCancelledAt.ShouldBe(Now.AddDays(1));

        patient.CancelDeletion(Now.AddDays(3));

        patient.DeletionCancelledAt.ShouldBe(Now.AddDays(3));
    }

    [Fact]
    public void Given_Patient_When_Anonymising_Then_AdministrativeDataIsErasedAndBirthDateKeepsOnlyTheYear()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult() with { Email = "a@b.ci", Address = "Cocody", EmergencyContactName = "Fatou", EmergencyContactPhone = Phone }, "PAT-2026-00001", Today, Now).Value;

        patient.Anonymise(Now);
        patient.Anonymise(Now);

        patient.FirstName.ShouldBe("Anonymised");
        patient.LastName.ShouldBe("Anonymised");
        patient.PhoneNumber.ShouldBeNull();
        patient.Email.ShouldBeNull();
        patient.Address.ShouldBeNull();
        patient.EmergencyContactName.ShouldBeNull();
        patient.KeycloakUserId.ShouldBeNull();
        patient.DateOfBirth.ShouldBe(new DateOnly(1990, 1, 1));
        patient.Status.ShouldBe(PatientStatus.Deleted);
    }

    [Fact]
    public void Given_NewValidPhone_When_ChangingPhone_Then_OldPhoneIsReturned()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        var old = patient.ChangePhone("+2250500000002", Now);

        old.Value.ShouldBe(Phone);
        patient.PhoneNumber.ShouldBe("+2250500000002");
    }

    [Theory]
    [InlineData("+2250700000001", "+225********01")]
    [InlineData("+2250700000099", "+225********99")]
    [InlineData("", "")]
    public void Given_Phone_When_Masking_Then_OnlyLastTwoDigitsAreVisible(string phone, string expected) =>
        PhoneNumbers.Mask(phone).ShouldBe(expected);

    [Fact]
    public void Given_NoIdentitySubject_When_Registering_Then_Refused() =>
        PatientAggregate.Register(" ", Phone, Adult(), "PAT-2026-00001", Today, Now).IsFailure.ShouldBeTrue();

    [Theory]
    [InlineData(" ", "Kone", 1990)]
    [InlineData("Awa", " ", 1990)]
    [InlineData("Awa", "Kone", 2027)]
    public void Given_MissingNameOrFutureBirthDate_When_RegisteringOrCreatingDependentOrUpdating_Then_Refused(string firstName, string lastName, int birthYear)
    {
        var details = new PatientDetails(firstName, lastName, new DateOnly(birthYear, 5, 12), "female");
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        PatientAggregate.Register("kc-1", Phone, details, "PAT-2026-00002", Today, Now).IsFailure.ShouldBeTrue();
        PatientAggregate.CreateDependent(details, "PAT-2026-00003", Now).IsFailure.ShouldBeTrue();
        patient.UpdateProfile(details, requireAdult: true, Today).IsFailure.ShouldBeTrue();
        patient.FirstName.ShouldBe("Awa");
    }

    [Fact]
    public void Given_InvalidNewPhone_When_ChangingPhone_Then_RefusedAndPhoneKept()
    {
        var patient = PatientAggregate.Register("kc-1", Phone, Adult(), "PAT-2026-00001", Today, Now).Value;

        patient.ChangePhone("+33612345678", Now).Error.Code.ShouldBe("patient.invalid_phone");
        patient.PhoneNumber.ShouldBe(Phone);
    }
}

/// <summary>Couvertures (RG-006) et liens de responsabilité (RG-004).</summary>
public class CoverageAndDependencyTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_CmuCoverage_When_Creating_Then_NeverVerified()
    {
        var coverage = Coverage.Create(Guid.NewGuid(), "CMU", "123456", null, null).Value;

        coverage.Kind.ShouldBe("cmu");
        coverage.Verified.ShouldBeFalse();
    }

    [Theory]
    [InlineData("mutuelle", "123")]
    [InlineData("cmu", " ")]
    public void Given_InvalidCoverage_When_Creating_Then_Refused(string kind, string number) =>
        Coverage.Create(Guid.NewGuid(), kind, number, null, null).Error.Code.ShouldBe("patient.invalid_coverage");

    [Fact]
    public void Given_LegalRepresentativeLink_When_ReadingKind_Then_GuardianKindMatches()
    {
        var link = Dependency.Create(Guid.NewGuid(), Guid.NewGuid(), "mother", true, Now).Value;
        var caregiver = Dependency.Create(Guid.NewGuid(), Guid.NewGuid(), "aunt", false, Now).Value;

        link.GuardianKind.ShouldBe("legal_representative");
        caregiver.GuardianKind.ShouldBe("caregiver");
    }

    [Fact]
    public void Given_NoRelationship_When_CreatingLink_Then_Refused() =>
        Dependency.Create(Guid.NewGuid(), Guid.NewGuid(), " ", true, Now).IsFailure.ShouldBeTrue();

    [Fact]
    public void Given_OpenedRequest_When_ReadingEffectiveDate_Then_ThirtyDaysLater() =>
        DeletionRequest.Open(Guid.NewGuid(), "kc-1", Now).EffectiveAt.ShouldBe(Now.AddDays(30));
}
