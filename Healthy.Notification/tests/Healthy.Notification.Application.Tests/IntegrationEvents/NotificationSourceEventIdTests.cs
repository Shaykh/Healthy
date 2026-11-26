using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>
/// Idempotence métier (D1, 2.5) : chacun des huit gestionnaires reporte l'<c>EventId</c> de l'événement dans
/// <c>SourceEventId</c>, clé de l'index unique d'idempotence.
/// </summary>
public sealed class NotificationSourceEventIdTests
{
    public static TheoryData<string> Handlers => new()
    {
        "patient.created", "billing.invoice.created", "appointment.cancelled", "appointment.completed",
        "appointment.created", "appointment.confirmed", "appointment.rescheduled", "appointment.noshow"
    };

    [Theory]
    [MemberData(nameof(Handlers))]
    public async Task Given_Event_When_Handling_Then_NotificationCarriesTheEventIdAsSourceEventId(string routingKey)
    {
        NotificationEntity? captured = null;
        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<NotificationEntity>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationEntity, CancellationToken>((n, _) => captured = n)
            .ReturnsAsync(Result.Success());

        var eventId = await HandleAsync(routingKey, repository.Object);

        captured.ShouldNotBeNull();
        captured.SourceEventId.ShouldBe(eventId);
    }

    private static async Task<Guid> HandleAsync(string routingKey, INotificationRepository repository)
    {
        var patientId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var start = DateTime.UtcNow.AddDays(1);
        var token = CancellationToken.None;

        switch (routingKey)
        {
            case "patient.created":
                {
                    var e = new PatientCreatedIntegrationEvent { PatientId = patientId, FirstName = "Awa", LastName = "Diop" };
                    await new PatientCreatedIntegrationEventHandler(repository, Logger<PatientCreatedIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "billing.invoice.created":
                {
                    var e = new InvoiceCreatedIntegrationEvent
                    {
                        InvoiceId = entityId,
                        PatientId = patientId,
                        InvoiceNumber = "INV-2026-00001",
                        Status = "Draft",
                        Amount = 10m,
                        Currency = "USD",
                        IssueDate = DateOnly.FromDateTime(DateTime.UtcNow)
                    };
                    await new InvoiceCreatedIntegrationEventHandler(repository, Logger<InvoiceCreatedIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.cancelled":
                {
                    var e = new AppointmentCancelledIntegrationEvent { AppointmentId = entityId, PatientId = patientId, Reason = "Test" };
                    await new AppointmentCancelledIntegrationEventHandler(repository, Logger<AppointmentCancelledIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.completed":
                {
                    var e = new AppointmentCompletedIntegrationEvent { AppointmentId = entityId, PatientId = patientId };
                    await new AppointmentCompletedIntegrationEventHandler(repository, Logger<AppointmentCompletedIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.created":
                {
                    var e = new AppointmentCreatedIntegrationEvent
                    {
                        AppointmentId = entityId,
                        PatientId = patientId,
                        StaffId = Guid.NewGuid(),
                        StartTime = start,
                        EndTime = start.AddMinutes(30)
                    };
                    await new AppointmentCreatedIntegrationEventHandler(repository, Logger<AppointmentCreatedIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.confirmed":
                {
                    var e = new AppointmentConfirmedIntegrationEvent { AppointmentId = entityId, PatientId = patientId };
                    await new AppointmentConfirmedIntegrationEventHandler(repository, Logger<AppointmentConfirmedIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.rescheduled":
                {
                    var e = new AppointmentRescheduledIntegrationEvent
                    {
                        AppointmentId = entityId,
                        PatientId = patientId,
                        OldStartTime = start,
                        OldEndTime = start.AddMinutes(30),
                        NewStartTime = start.AddDays(1),
                        NewEndTime = start.AddDays(1).AddMinutes(30)
                    };
                    await new AppointmentRescheduledIntegrationEventHandler(repository, Logger<AppointmentRescheduledIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            case "appointment.noshow":
                {
                    var e = new AppointmentNoShowIntegrationEvent { AppointmentId = entityId, PatientId = patientId };
                    await new AppointmentNoShowIntegrationEventHandler(repository, Logger<AppointmentNoShowIntegrationEventHandler>()).HandleAsync(e, token);
                    return e.EventId;
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(routingKey), routingKey, "Unknown routing key.");
        }
    }

    private static ILogger<T> Logger<T>() => new Mock<ILogger<T>>().Object;
}
