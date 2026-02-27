using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Billing.Domain;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.IntegrationEvents;

public class AppointmentCompletedIntegrationEventHandlerTests
{
    private readonly Mock<IMediator> _mediatorMock;
    private readonly Mock<ILogger<AppointmentCompletedIntegrationEventHandler>> _loggerMock;
    private readonly AppointmentCompletedIntegrationEventHandler _handler;

    public AppointmentCompletedIntegrationEventHandlerTests()
    {
        _mediatorMock = new Mock<IMediator>();
        _loggerMock = new Mock<ILogger<AppointmentCompletedIntegrationEventHandler>>();
        _handler = new AppointmentCompletedIntegrationEventHandler(_mediatorMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenHandling_ThenSendsCreateInvoiceCommandWithDraftAndCorrectPatientId()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var occurredOn = DateTime.UtcNow.AddMinutes(-1);
        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            OccurredOn = occurredOn
        };

        var expectedInvoiceId = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new DTOs.InvoiceResponse
            {
                Id = expectedInvoiceId,
                PatientId = patientId,
                InvoiceNumber = "INV-2025-00001",
                Status = InvoiceStatus.Draft,
                Amount = 0,
                Currency = "USD",
                IssueDate = DateOnly.FromDateTime(DateTime.UtcNow),
                DueDate = null,
                Description = $"Appointment completed ({appointmentId:N})"
            }));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _mediatorMock.Verify(
            m => m.Send(
                It.Is<CreateInvoiceCommand>(c =>
                    c.PatientId == patientId &&
                    c.Status == InvoiceStatus.Draft &&
                    c.Amount == 0 &&
                    c.Currency == "USD" &&
                    c.Description != null && c.Description.Contains(appointmentId.ToString("N"))),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenCreateInvoiceFails_ThenHandlerDoesNotThrow()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            OccurredOn = DateTime.UtcNow
        };

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(Error.Validation("Validation failed")));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();

        _mediatorMock.Verify(
            m => m.Send(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
