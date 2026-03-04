using Healthy.Billing.Application.DTOs;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Mappings;

/// <summary>
/// Extension methods for mapping Invoice aggregates to DTOs.
/// </summary>
public static class InvoiceMappingExtensions
{
    /// <summary>
    /// Maps an Invoice aggregate to an InvoiceResponse.
    /// </summary>
    public static InvoiceResponse ToResponse(this InvoiceAggregate invoice)
    {
        return new InvoiceResponse
        {
            Id = invoice.Id,
            PatientId = invoice.PatientId,
            InvoiceNumber = invoice.InvoiceNumber,
            Status = invoice.Status,
            Amount = invoice.Amount,
            Currency = invoice.Currency,
            IssueDate = invoice.IssueDate,
            DueDate = invoice.DueDate,
            Description = invoice.Description,
            AppointmentId = invoice.AppointmentId
        };
    }

    /// <summary>
    /// Maps a collection of Invoice aggregates to InvoiceResponse collection.
    /// </summary>
    public static IEnumerable<InvoiceResponse> ToResponse(this IEnumerable<InvoiceAggregate> invoiceList)
    {
        return invoiceList.Select(ToResponse);
    }
}
