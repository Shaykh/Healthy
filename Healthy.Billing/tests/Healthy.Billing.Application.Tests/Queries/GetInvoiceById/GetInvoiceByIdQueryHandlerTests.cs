using Healthy.Billing.Application.Queries.GetInvoiceById;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Queries.GetInvoiceById;

public class GetInvoiceByIdQueryHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly GetInvoiceByIdQueryHandler _handler;

    public GetInvoiceByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _handler = new GetInvoiceByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenHandling_ThenReturnsInvoiceResponse()
    {
        var invoice = TestDataBuilder.CreateInvoice();
        var query = new GetInvoiceByIdQuery(invoice.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<InvoiceAggregate>(invoice));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Id.ShouldBe(invoice.Id);
        result.Value.InvoiceNumber.ShouldBe(invoice.InvoiceNumber);
    }

    [Fact]
    public async Task GivenNonExistentInvoice_WhenHandling_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        var query = new GetInvoiceByIdQuery(id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", id)));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
