using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Staff.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Staff.Application.DomainEvents.Handlers;

public sealed class StaffUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<StaffUpdatedEventHandler> logger)
    : IDomainEventHandler<StaffUpdatedEvent>
{
    public async Task HandleAsync(StaffUpdatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Staff updated: StaffId={StaffId}, EmployeeNumber={EmployeeNumber}", domainEvent.StaffId, domainEvent.EmployeeNumber);

        var integrationEvent = new StaffUpdatedIntegrationEvent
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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "staff.staff.updated",
            typeof(StaffUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
