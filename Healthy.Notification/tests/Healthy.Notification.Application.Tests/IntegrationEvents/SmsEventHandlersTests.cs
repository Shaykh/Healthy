using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>Consommateurs SMS de Notification (D8, CT-13-020) : projection du téléphone, SMS aux deux numéros, suppression demandée puis effective.</summary>
public sealed class SmsEventHandlersTests
{
    private const string OldPhone = "+2250700000001";
    private const string NewPhone = "+2250700000002";
    private static readonly Guid PatientId = Guid.NewGuid();

    private readonly Mock<IPatientContactRepository> _contacts = new();
    private readonly Mock<ISmsDispatcher> _dispatcher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private void GivenContact(string phone = OldPhone) =>
        _contacts.Setup(c => c.GetAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(PatientContact.Create(PatientId, phone, DateTime.UtcNow.AddDays(-1)));

    [Fact]
    public async Task Given_PatientRegistered_When_Handling_Then_PhoneIsProjectedWithoutAnySms()
    {
        PatientContact? added = null;
        _contacts.Setup(c => c.AddAsync(It.IsAny<PatientContact>(), It.IsAny<CancellationToken>()))
            .Callback<PatientContact, CancellationToken>((c, _) => added = c).Returns(Task.CompletedTask);
        var handler = new PatientRegisteredIntegrationEventHandler(_contacts.Object, _unitOfWork.Object, NullLogger<PatientRegisteredIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = PatientId, Phone = OldPhone });

        added.ShouldNotBeNull();
        added.Id.ShouldBe(PatientId);
        added.Phone.ShouldBe(OldPhone);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ContactProjected_When_ReplayingAnOlderRegistration_Then_StateIsUnchanged()
    {
        var existing = PatientContact.Create(PatientId, NewPhone, DateTime.UtcNow);
        _contacts.Setup(c => c.GetAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var handler = new PatientRegisteredIntegrationEventHandler(_contacts.Object, _unitOfWork.Object, NullLogger<PatientRegisteredIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = PatientId, Phone = OldPhone, OccurredOn = DateTime.UtcNow.AddDays(-3) });

        existing.Phone.ShouldBe(NewPhone);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_PhoneChanged_When_Handling_Then_BothNumbersGetAnSmsAndTheContactIsUpdated()
    {
        GivenContact();
        var contact = await _contacts.Object.GetAsync(PatientId);
        var handler = new PatientPhoneChangedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, _unitOfWork.Object);
        var integrationEvent = new PatientPhoneChangedIntegrationEvent { PatientId = PatientId, OldPhone = OldPhone, NewPhone = NewPhone, ChangedAt = DateTime.UtcNow };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(integrationEvent.EventId, SmsTemplateCodes.PhoneChangedOld, $"{PatientId}:old", PatientId, OldPhone, SmsTemplates.PhoneChangedOld(), It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.Verify(d => d.SendOnceAsync(integrationEvent.EventId, SmsTemplateCodes.PhoneChangedNew, $"{PatientId}:new", PatientId, NewPhone, SmsTemplates.PhoneChangedNew(), It.IsAny<CancellationToken>()), Times.Once);
        contact!.Phone.ShouldBe(NewPhone);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoContactYet_When_PhoneChanged_Then_SmsAreStillSentAndTheContactIsCreated()
    {
        PatientContact? added = null;
        _contacts.Setup(c => c.AddAsync(It.IsAny<PatientContact>(), It.IsAny<CancellationToken>()))
            .Callback<PatientContact, CancellationToken>((c, _) => added = c).Returns(Task.CompletedTask);
        var handler = new PatientPhoneChangedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, _unitOfWork.Object);

        await handler.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = PatientId, OldPhone = OldPhone, NewPhone = NewPhone });

        _dispatcher.Verify(d => d.SendOnceAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), PatientId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        added.ShouldNotBeNull().Phone.ShouldBe(NewPhone);
    }

    [Fact]
    public async Task Given_SendFailureOnTheOldNumber_When_PhoneChanged_Then_ExceptionPropagatesBeforeAnyProjectionChange()
    {
        GivenContact();
        _dispatcher.Setup(d => d.SendOnceAsync(It.IsAny<Guid>(), SmsTemplateCodes.PhoneChangedOld, It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("sms down"));
        var handler = new PatientPhoneChangedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, _unitOfWork.Object);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = PatientId, OldPhone = OldPhone, NewPhone = NewPhone }));

        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_DeletionRequested_When_Handling_Then_SmsWithTheEffectiveDateIsSentToTheProjectedNumber()
    {
        GivenContact();
        var handler = new PatientDeletionRequestedIntegrationEventHandler(_dispatcher.Object, _contacts.Object);
        var effectiveAt = new DateTime(2027, 1, 13, 8, 0, 0, DateTimeKind.Utc);
        var integrationEvent = new PatientDeletionRequestedIntegrationEvent { PatientId = PatientId, RequestedAt = effectiveAt.AddDays(-30), EffectiveAt = effectiveAt };

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(
            integrationEvent.EventId, SmsTemplateCodes.DeletionRequested, PatientId.ToString(), PatientId, OldPhone, It.Is<string>(t => t.Contains("13/01/2027")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_NoContactYet_When_DeletionRequested_Then_ExceptionForRetryAndNoSms()
    {
        var handler = new PatientDeletionRequestedIntegrationEventHandler(_dispatcher.Object, _contacts.Object);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new PatientDeletionRequestedIntegrationEvent { PatientId = PatientId, EffectiveAt = DateTime.UtcNow.AddDays(30) }));

        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_AccountDeleted_When_Handling_Then_SmsIsSentBeforeTheContactIsPurged()
    {
        GivenContact();
        var contact = await _contacts.Object.GetAsync(PatientId);
        var calls = new List<string>();
        _dispatcher.Setup(d => d.SendOnceAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add(contact!.IsPurged ? "purged-too-early" : "sms")).ReturnsAsync(true);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Callback(() => calls.Add("save")).Returns(Task.CompletedTask);
        var handler = new PatientAccountDeletedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, Mock.Of<IScheduledNotificationRepository>(), Mock.Of<IAppNotificationRepository>(), Mock.Of<INotificationPreferenceRepository>(), Mock.Of<IEstablishmentContextAccessor>(), _unitOfWork.Object, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = PatientId });

        calls.ShouldBe(["sms", "save"]);
        contact!.IsPurged.ShouldBeTrue();
        contact.Phone.ShouldBeEmpty();
        _dispatcher.Verify(d => d.SendOnceAsync(It.IsAny<Guid>(), SmsTemplateCodes.AccountDeleted, PatientId.ToString(), PatientId, OldPhone, SmsTemplates.AccountDeleted(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_SendFailure_When_AccountDeleted_Then_ContactIsNotPurged()
    {
        GivenContact();
        var contact = await _contacts.Object.GetAsync(PatientId);
        _dispatcher.Setup(d => d.SendOnceAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("sms down"));
        var handler = new PatientAccountDeletedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, Mock.Of<IScheduledNotificationRepository>(), Mock.Of<IAppNotificationRepository>(), Mock.Of<INotificationPreferenceRepository>(), Mock.Of<IEstablishmentContextAccessor>(), _unitOfWork.Object, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(() => handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = PatientId }));

        contact!.IsPurged.ShouldBeFalse();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ContactAlreadyPurgedAndSmsSent_When_AccountDeletedIsReplayed_Then_NothingHappens()
    {
        var integrationEvent = new PatientAccountDeletedIntegrationEvent { PatientId = PatientId };
        _dispatcher.Setup(d => d.WasSentAsync(integrationEvent.EventId, SmsTemplateCodes.AccountDeleted, PatientId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new PatientAccountDeletedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, Mock.Of<IScheduledNotificationRepository>(), Mock.Of<IAppNotificationRepository>(), Mock.Of<INotificationPreferenceRepository>(), Mock.Of<IEstablishmentContextAccessor>(), _unitOfWork.Object, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ContactPurged_When_RegisteredOrPhoneChangedArrivesLate_Then_NoContactIsRecreated()
    {
        var tombstone = PatientContact.Create(PatientId, OldPhone, DateTime.UtcNow.AddDays(-1));
        tombstone.Purge();
        _contacts.Setup(c => c.GetAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(tombstone);
        var registered = new PatientRegisteredIntegrationEventHandler(_contacts.Object, _unitOfWork.Object, NullLogger<PatientRegisteredIntegrationEventHandler>.Instance);
        var phoneChanged = new PatientPhoneChangedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, _unitOfWork.Object);

        await registered.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = PatientId, Phone = OldPhone, OccurredOn = DateTime.UtcNow });
        await phoneChanged.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = PatientId, OldPhone = OldPhone, NewPhone = NewPhone, ChangedAt = DateTime.UtcNow });

        tombstone.IsPurged.ShouldBeTrue();
        tombstone.Phone.ShouldBeEmpty();
        _contacts.Verify(c => c.AddAsync(It.IsAny<PatientContact>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ContactPurged_When_DeletionRequestedArrivesLate_Then_NoSmsIsSent()
    {
        var tombstone = PatientContact.Create(PatientId, OldPhone, DateTime.UtcNow.AddDays(-1));
        tombstone.Purge();
        _contacts.Setup(c => c.GetAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(tombstone);
        var handler = new PatientDeletionRequestedIntegrationEventHandler(_dispatcher.Object, _contacts.Object);

        await handler.HandleAsync(new PatientDeletionRequestedIntegrationEvent { PatientId = PatientId, EffectiveAt = DateTime.UtcNow.AddDays(30) });

        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ContactPurgedAndSmsSent_When_AccountDeletedIsReplayed_Then_NothingHappens()
    {
        var tombstone = PatientContact.Create(PatientId, OldPhone, DateTime.UtcNow.AddDays(-1));
        tombstone.Purge();
        _contacts.Setup(c => c.GetAsync(PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(tombstone);
        var integrationEvent = new PatientAccountDeletedIntegrationEvent { PatientId = PatientId };
        _dispatcher.Setup(d => d.WasSentAsync(integrationEvent.EventId, SmsTemplateCodes.AccountDeleted, PatientId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new PatientAccountDeletedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, Mock.Of<IScheduledNotificationRepository>(), Mock.Of<IAppNotificationRepository>(), Mock.Of<INotificationPreferenceRepository>(), Mock.Of<IEstablishmentContextAccessor>(), _unitOfWork.Object, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(integrationEvent);

        _dispatcher.Verify(d => d.SendOnceAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ContactMissingAndSmsNeverSent_When_AccountDeleted_Then_ExceptionForRetry()
    {
        var handler = new PatientAccountDeletedIntegrationEventHandler(_dispatcher.Object, _contacts.Object, Mock.Of<IScheduledNotificationRepository>(), Mock.Of<IAppNotificationRepository>(), Mock.Of<INotificationPreferenceRepository>(), Mock.Of<IEstablishmentContextAccessor>(), _unitOfWork.Object, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(() => handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = PatientId }));
    }
}
