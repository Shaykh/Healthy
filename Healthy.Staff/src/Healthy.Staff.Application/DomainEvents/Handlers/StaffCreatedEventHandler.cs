using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Staff.Domain.Events;
using Healthy.Shared.IntegrationEvents.Staff;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.DomainEvents.Handlers;

public sealed class StaffCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<StaffCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<StaffCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<StaffCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Staff created: StaffId={StaffId}, EmployeeNumber={EmployeeNumber}", domainEvent.StaffId, domainEvent.EmployeeNumber);

        var integrationEvent = new StaffCreatedIntegrationEvent
        {
            StaffId = domainEvent.StaffId,
            FirstName = domainEvent.FirstName,
            LastName = domainEvent.LastName,
            EmployeeNumber = domainEvent.EmployeeNumber,
            StaffType = domainEvent.StaffType.ToString(),
            Role = domainEvent.Role,
            Department = domainEvent.Department,
            Specialties = domainEvent.Specialties.ToList(),
            Schedule = domainEvent.Schedule.Select(s => new StaffScheduleEntryDto { DayOfWeek = s.DayOfWeek, StartTime = s.StartTime.ToString("HH:mm"), EndTime = s.EndTime.ToString("HH:mm") }).ToList(),
            Email = domainEvent.Email,
            PhoneNumber = domainEvent.PhoneNumber,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "staff.staff.created",
            typeof(StaffCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
