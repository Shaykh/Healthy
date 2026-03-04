using Healthy.Billing.Domain;
using Shouldly;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Helpers;

public static class TestDataBuilder
{
    public static InvoiceAggregate CreateInvoice(
        Guid? patientId = null,
        string invoiceNumber = "INV-2025-00001",
        InvoiceStatus status = InvoiceStatus.Draft,
        decimal amount = 100m,
        string currency = "USD",
        DateOnly? issueDate = null,
        DateOnly? dueDate = null,
        string? description = null,
        Guid? appointmentId = null)
    {
        var pid = patientId ?? Guid.NewGuid();
        var result = InvoiceAggregate.Create(
            pid,
            invoiceNumber,
            status,
            amount,
            currency,
            issueDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            dueDate,
            description,
            appointmentId);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
