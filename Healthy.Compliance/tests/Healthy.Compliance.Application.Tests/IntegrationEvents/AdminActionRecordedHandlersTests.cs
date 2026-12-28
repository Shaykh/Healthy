using Healthy.Compliance.Application.IntegrationEvents;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.IntegrationEvents;

public sealed class AdminActionRecordedHandlersTests
{
    private readonly Mock<IAdminAuditRepository> _repository = new();

    private static StaffAdminActionRecordedIntegrationEvent StaffEvent() => new()
    {
        ActorId = "kc-verifier",
        ActorRoles = ["verifier"],
        Action = "verify",
        SubjectKind = "professional",
        SubjectId = Guid.NewGuid().ToString(),
        Reason = null,
        OccurredAt = new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public async Task Given_StaffAuditEvent_When_Handled_Then_EntryAppendedWithTheEventIdAsIdempotencyKey()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var integrationEvent = StaffEvent();

        await new StaffAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<StaffAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(integrationEvent);

        _repository.Verify(r => r.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.SourceEventId == integrationEvent.EventId && e.Source == "staff" && e.Action == "verify" && e.ActorId == "kc-verifier"
                && e.OccurredAt == integrationEvent.OccurredAt),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_DuplicateDelivery_When_Handled_Then_IgnoredWithoutError()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Error.Duplicate("exists")));

        await new StaffAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<StaffAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(StaffEvent());
    }

    [Fact]
    public async Task Given_PersistenceFailure_When_Handled_Then_Throws()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Error.Internal("db")));

        await Should.ThrowAsync<InvalidOperationException>(() =>
            new StaffAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<StaffAdminActionRecordedIntegrationEventHandler>.Instance).HandleAsync(StaffEvent()));
    }

    [Fact]
    public async Task Given_DirectoryAuditEvent_When_Handled_Then_EntryAppendedWithDirectorySource()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var integrationEvent = new DirectoryAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-admin",
            ActorRoles = ["platform_admin"],
            Action = "upsert-referential",
            SubjectKind = "referential",
            SubjectId = "specialties/CARDIO",
            Reason = "new specialty",
            OccurredAt = DateTime.UtcNow
        };

        await new DirectoryAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<DirectoryAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(integrationEvent);

        _repository.Verify(r => r.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.Source == "directory" && e.SubjectId == "specialties/CARDIO" && e.Reason == "new specialty" && e.SourceEventId == integrationEvent.EventId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PatientAuditEvent_When_Handled_Then_EntryAppendedWithPatientSource()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var integrationEvent = new PatientAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-support",
            ActorRoles = ["support"],
            Action = "support-change-phone",
            SubjectKind = "patient",
            SubjectId = Guid.NewGuid().ToString(),
            Reason = "identity checked by phone",
            OccurredAt = DateTime.UtcNow
        };

        await new PatientAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<PatientAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(integrationEvent);

        _repository.Verify(r => r.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.Source == "patient" && e.SubjectKind == "patient" && e.Action == "support-change-phone" && e.SourceEventId == integrationEvent.EventId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PaymentAuditEvent_When_Handled_Then_EntryAppendedWithPaymentSource()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var integrationEvent = new Healthy.Shared.IntegrationEvents.Payment.PaymentAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-admin",
            ActorRoles = ["platform_admin"],
            Action = "view-payment",
            SubjectKind = "payment",
            SubjectId = Guid.NewGuid().ToString(),
            OccurredAt = DateTime.UtcNow
        };

        await new PaymentAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<PaymentAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(integrationEvent);

        _repository.Verify(r => r.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.Source == "payment" && e.SubjectKind == "payment" && e.Action == "view-payment" && e.SourceEventId == integrationEvent.EventId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_AppointmentAuditEvent_When_Handled_Then_EntryAppendedWithAppointmentSource()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var integrationEvent = new Healthy.Shared.IntegrationEvents.Appointment.AppointmentAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-support",
            ActorRoles = ["support"],
            Action = "support-view-appointments",
            SubjectKind = "patient",
            SubjectId = Guid.NewGuid().ToString(),
            OccurredAt = DateTime.UtcNow
        };

        await new AppointmentAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<AppointmentAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(integrationEvent);

        _repository.Verify(r => r.AppendAsync(
            It.Is<AdminAuditEntry>(e => e.Source == "appointment" && e.SubjectKind == "patient" && e.Action == "support-view-appointments" && e.SourceEventId == integrationEvent.EventId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Healthy.Shared.IntegrationEvents.Appointment.AppointmentAdminActionRecordedIntegrationEvent AppointmentEvent() => new()
    {
        ActorId = "kc-support",
        ActorRoles = ["support"],
        Action = "support-view-appointments",
        SubjectKind = "patient",
        SubjectId = Guid.NewGuid().ToString(),
        OccurredAt = new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc)
    };

    private Task HandleAppointmentAsync() =>
        new AppointmentAdminActionRecordedIntegrationEventHandler(_repository.Object, NullLogger<AppointmentAdminActionRecordedIntegrationEventHandler>.Instance)
            .HandleAsync(AppointmentEvent());

    [Fact]
    public async Task Given_DuplicateAppointmentAudit_When_Handled_Then_IgnoredWithoutError()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Error.Duplicate("exists")));

        await Should.NotThrowAsync(HandleAppointmentAsync);
    }

    [Fact]
    public async Task Given_AppointmentAuditPersistenceFailure_When_Handled_Then_Throws()
    {
        _repository.Setup(r => r.AppendAsync(It.IsAny<AdminAuditEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Error.Internal("db")));

        await Should.ThrowAsync<InvalidOperationException>(HandleAppointmentAsync);
    }
}
