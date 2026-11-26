using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Tests.Queries.GetMedicalRecordsByPatientId;

public class GetMedicalRecordsByPatientIdQueryHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly GetMedicalRecordsByPatientIdQueryHandler _handler;

    public GetMedicalRecordsByPatientIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _handler = new GetMedicalRecordsByPatientIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidQuery_WhenHandling_ThenReturnsPaginatedList()
    {
        var patientId = Guid.NewGuid();
        var record = TestDataBuilder.CreateRecord(patientId);
        var query = new GetMedicalRecordsByPatientIdQuery(patientId, null, 1, 20);

        _repositoryMock
            .Setup(r => r.GetByPatientIdAsync(patientId, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<MedicalRecordAggregate>>(new[] { record }));

        _repositoryMock
            .Setup(r => r.GetTotalCountByPatientIdAsync(patientId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.Count.ShouldBe(1);
        result.Value.TotalCount.ShouldBe(1);
    }
}
