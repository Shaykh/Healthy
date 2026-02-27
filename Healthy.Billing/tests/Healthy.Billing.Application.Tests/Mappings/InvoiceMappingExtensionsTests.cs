using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Mappings;

public class InvoiceMappingExtensionsTests
{
    [Fact]
    public void ToResponse_MapsAllProperties()
    {
        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var dueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var invoice = TestDataBuilder.CreateInvoice(
            invoiceNumber: "INV-2025-00042",
            status: InvoiceStatus.Issued,
            amount: 199.99m,
            currency: "EUR",
            issueDate: issueDate,
            dueDate: dueDate,
            description: "Consultation fee");

        var response = invoice.ToResponse();

        response.ShouldNotBeNull();
        response.Id.ShouldBe(invoice.Id);
        response.PatientId.ShouldBe(invoice.PatientId);
        response.InvoiceNumber.ShouldBe("INV-2025-00042");
        response.Status.ShouldBe(InvoiceStatus.Issued);
        response.Amount.ShouldBe(199.99m);
        response.Currency.ShouldBe("EUR");
        response.IssueDate.ShouldBe(issueDate);
        response.DueDate.ShouldBe(dueDate);
        response.Description.ShouldBe("Consultation fee");
    }

    [Fact]
    public void ToResponse_Collection_MapsAllItems()
    {
        var invoice1 = TestDataBuilder.CreateInvoice(invoiceNumber: "INV-2025-00001");
        var invoice2 = TestDataBuilder.CreateInvoice(invoiceNumber: "INV-2025-00002");
        var list = new[] { invoice1, invoice2 };

        var responses = list.ToResponse().ToList();

        responses.Count.ShouldBe(2);
        responses[0].Id.ShouldBe(invoice1.Id);
        responses[0].InvoiceNumber.ShouldBe("INV-2025-00001");
        responses[1].Id.ShouldBe(invoice2.Id);
        responses[1].InvoiceNumber.ShouldBe("INV-2025-00002");
    }
}
