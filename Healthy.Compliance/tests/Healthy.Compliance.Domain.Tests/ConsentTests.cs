using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class ConsentTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Patient = Guid.NewGuid();
    private static readonly Guid Guardian = Guid.NewGuid();

    [Fact]
    public void Given_ValidConsent_When_Granting_Then_ActiveAndRaisesEventWithIdentifiersOnly()
    {
        var result = Consent.Grant(Patient, ConsentKinds.TermsOfUse, "2026-12", Guardian, Now);

        result.IsSuccess.ShouldBeTrue();
        var consent = result.Value;
        consent.IsActive.ShouldBeTrue();
        consent.GrantedAt.ShouldBe(Now);
        var raised = consent.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ConsentGrantedEvent>();
        raised.ConsentId.ShouldBe(consent.Id);
        raised.PatientId.ShouldBe(Patient);
        raised.GrantedByPatientId.ShouldBe(Guardian);
        raised.Kind.ShouldBe("terms_of_use");
        raised.Version.ShouldBe("2026-12");
    }

    [Fact]
    public void Given_UnknownKind_When_Granting_Then_ValidationFailure()
    {
        var result = Consent.Grant(Patient, "newsletter", "2026-12", Patient, Now);

        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Code.ShouldBe("compliance.unknown_consent_kind");
    }

    [Fact]
    public void Given_ActiveConsent_When_Revoking_Then_KeptWithRevocationDateAndEventKeepsTheGranter()
    {
        var consent = Consent.Grant(Patient, ConsentKinds.DataProcessing, "2026-12", Guardian, Now).Value;
        consent.ClearDomainEvents();

        var changed = consent.Revoke(Now.AddDays(1));

        changed.ShouldBeTrue();
        consent.IsActive.ShouldBeFalse();
        consent.RevokedAt.ShouldBe(Now.AddDays(1));
        var raised = consent.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ConsentRevokedEvent>();
        raised.GrantedByPatientId.ShouldBe(Guardian);
    }

    [Fact]
    public void Given_RevokedConsent_When_RevokingAgain_Then_NoChangeAndNoEvent()
    {
        var consent = Consent.Grant(Patient, ConsentKinds.DataProcessing, "2026-12", Patient, Now).Value;
        consent.Revoke(Now);
        consent.ClearDomainEvents();

        consent.Revoke(Now.AddHours(1)).ShouldBeFalse();

        consent.RevokedAt.ShouldBe(Now);
        consent.DomainEvents.ShouldBeEmpty();
    }
}
