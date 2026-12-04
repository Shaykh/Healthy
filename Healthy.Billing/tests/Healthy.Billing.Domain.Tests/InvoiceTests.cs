using Healthy.Shared.Domain.Common;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Domain.Tests;

public class InvoiceTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var patientId = Guid.NewGuid();
        var result = InvoiceAggregate.Create(
            patientId,
            "INV-2025-00001",
            InvoiceStatus.Draft,
            150.50m,
            "USD",
            DateOnly.FromDateTime(DateTime.UtcNow),
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
            "Consultation");

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.InvoiceNumber.ShouldBe("INV-2025-00001");
        result.Value.Status.ShouldBe(InvoiceStatus.Draft);
        result.Value.Amount.ShouldBe(150.50m);
        result.Value.Currency.ShouldBe("USD");
        result.Value.Description.ShouldBe("Consultation");
    }

    [Fact]
    public void Create_WithEmptyPatientId_ReturnsFailure()
    {
        var result = InvoiceAggregate.Create(
            Guid.Empty,
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "USD");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithNegativeAmount_ReturnsFailure()
    {
        var result = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            -10m,
            "USD");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyCurrency_ReturnsFailure()
    {
        var result = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyInvoiceNumber_ReturnsFailure()
    {
        var result = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "   ",
            InvoiceStatus.Draft,
            100m,
            "USD");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithValidData_ReturnsSuccess()
    {
        var createResult = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "USD");
        createResult.IsSuccess.ShouldBeTrue();
        var invoice = createResult.Value;

        var updateResult = invoice.Update(InvoiceStatus.Issued, 120m, "USD", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)), "Updated");

        updateResult.IsSuccess.ShouldBeTrue();
        invoice.Status.ShouldBe(InvoiceStatus.Issued);
        invoice.Amount.ShouldBe(120m);
        invoice.Description.ShouldBe("Updated");
    }

    [Fact]
    public void Update_WithNegativeAmount_ReturnsFailure()
    {
        var createResult = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "USD");
        createResult.IsSuccess.ShouldBeTrue();
        var invoice = createResult.Value;

        var updateResult = invoice.Update(InvoiceStatus.Draft, -50m, "USD", null, null);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithEmptyCurrency_ReturnsFailure()
    {
        var createResult = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "USD");
        createResult.IsSuccess.ShouldBeTrue();
        var invoice = createResult.Value;

        var updateResult = invoice.Update(InvoiceStatus.Draft, 100m, "  ", null, null);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }
}
