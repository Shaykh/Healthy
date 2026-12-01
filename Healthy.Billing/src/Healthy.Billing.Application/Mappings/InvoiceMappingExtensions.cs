using Healthy.Billing.Application.DTOs;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Mappings;

/// <summary>
/// Méthodes d'extension de conversion des agrégats <c>Invoice</c> en DTO.
/// </summary>
public static class InvoiceMappingExtensions
{
    /// <summary>
    /// Convertit un agrégat <c>Invoice</c> en <c>InvoiceResponse</c>.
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
    /// Convertit une collection d'agrégats <c>Invoice</c> en collection de <c>InvoiceResponse</c>.
    /// </summary>
    public static IEnumerable<InvoiceResponse> ToResponse(this IEnumerable<InvoiceAggregate> invoiceList)
    {
        return invoiceList.Select(ToResponse);
    }
}
