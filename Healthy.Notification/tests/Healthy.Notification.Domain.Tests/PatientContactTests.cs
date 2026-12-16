using Healthy.Notification.Domain.Entities;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Domain.Tests;

public sealed class PatientContactTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_NewerEvent_When_ApplyingPhone_Then_StateIsReplaced()
    {
        var contact = PatientContact.Create(Guid.NewGuid(), " +2250700000001 ", Now);

        contact.Phone.ShouldBe("+2250700000001");
        contact.Apply("+2250700000002", Now.AddMinutes(1)).ShouldBeTrue();
        contact.Phone.ShouldBe("+2250700000002");
    }

    [Fact]
    public void Given_OlderEvent_When_ApplyingPhone_Then_StateIsKept()
    {
        var contact = PatientContact.Create(Guid.NewGuid(), "+2250700000001", Now);

        contact.Apply("+2250700000002", Now.AddMinutes(-1)).ShouldBeFalse();
        contact.Phone.ShouldBe("+2250700000001");
    }

    [Fact]
    public void Given_Contact_When_Purged_Then_PhoneIsErasedAndTheRowStaysAsTombstone()
    {
        var contact = PatientContact.Create(Guid.NewGuid(), "+2250700000001", Now);

        contact.Purge();

        contact.IsPurged.ShouldBeTrue();
        contact.Phone.ShouldBeEmpty();
        contact.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public void Given_PurgedContact_When_ApplyingANewerPhone_Then_TheTombstoneIsKept()
    {
        var contact = PatientContact.Create(Guid.NewGuid(), "+2250700000001", Now);
        contact.Purge();

        contact.Apply("+2250700000002", Now.AddDays(1)).ShouldBeFalse();
        contact.Phone.ShouldBeEmpty();
        contact.IsPurged.ShouldBeTrue();
    }
    [Fact]
    public void Given_SentSms_When_Creating_Then_StatusIsSentAndOnlyTheMaskedPhoneIsKept()
    {
        var log = SmsLog.Sent(Guid.NewGuid(), "account-deleted", "p-1", Guid.NewGuid(), "+***89", Now);

        log.Status.ShouldBe("sent");
        log.MaskedPhone.ShouldBe("+***89");
    }
}
