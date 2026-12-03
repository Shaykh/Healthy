using Healthy.Billing.Application.Queries.GetInvoices;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Queries.GetInvoices;

public class GetInvoicesQueryHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly GetInvoicesQueryHandler _handler;

    public GetInvoicesQueryHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _handler = new GetInvoicesQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenNoFilters_WhenHandling_ThenReturnsPaginatedList()
    {
        var invoice = TestDataBuilder.CreateInvoice();
        var query = new GetInvoicesQuery(PatientId: null, Status: null, Page: 1, PageSize: 20);

        _repositoryMock
            .Setup(r => r.GetAsync(null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<InvoiceAggregate>>(new[] { invoice }));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Items.Count.ShouldBe(1);
        result.Value.Page.ShouldBe(1);
        result.Value.PageSize.ShouldBe(20);
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Items[0].Id.ShouldBe(invoice.Id);
    }

    [Fact]
    public async Task GivenPatientIdAndStatus_WhenHandling_ThenSendsCorrectParamsToRepository()
    {
        var patientId = Guid.NewGuid();
        var query = new GetInvoicesQuery(PatientId: patientId, Status: InvoiceStatus.Paid, Page: 2, PageSize: 10);

        _repositoryMock
            .Setup(r => r.GetAsync(patientId, InvoiceStatus.Paid, 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<InvoiceAggregate>>([]));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(patientId, InvoiceStatus.Paid, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(0));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.TotalCount.ShouldBe(0);
        _repositoryMock.Verify(r => r.GetAsync(patientId, InvoiceStatus.Paid, 2, 10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenRepositoryFails_WhenHandling_ThenReturnsFailure()
    {
        var query = new GetInvoicesQuery();

        _repositoryMock
            .Setup(r => r.GetAsync(It.IsAny<Guid?>(), It.IsAny<InvoiceStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IEnumerable<InvoiceAggregate>>(Error.Internal("DB error")));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }
}
