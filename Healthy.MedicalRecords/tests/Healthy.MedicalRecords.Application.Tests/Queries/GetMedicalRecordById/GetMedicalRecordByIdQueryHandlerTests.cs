using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Tests.Queries.GetMedicalRecordById;

public class GetMedicalRecordByIdQueryHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly GetMedicalRecordByIdQueryHandler _handler;

    public GetMedicalRecordByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _handler = new GetMedicalRecordByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidId_WhenHandling_ThenReturnsRecord()
    {
        var record = TestDataBuilder.CreateRecord(title: "Checkup");
        var query = new GetMedicalRecordByIdQuery(record.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(record));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(record.Id);
        result.Value.Title.ShouldBe("Checkup");
    }

    [Fact]
    public async Task GivenNonExistentId_WhenHandling_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordAggregate>(Error.NotFound("MedicalRecord", id)));

        var result = await _handler.HandleAsync(new GetMedicalRecordByIdQuery(id), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
