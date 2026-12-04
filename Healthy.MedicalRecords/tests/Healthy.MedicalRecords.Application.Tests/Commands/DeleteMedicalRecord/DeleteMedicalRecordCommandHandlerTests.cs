using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Tests.Commands.DeleteMedicalRecord;

public class DeleteMedicalRecordCommandHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly DeleteMedicalRecordCommandHandler _handler;

    public DeleteMedicalRecordCommandHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _handler = new DeleteMedicalRecordCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingRecord_WhenHandling_ThenSaveChangesIsCalled()
    {
        var record = TestDataBuilder.CreateRecord();

        _repositoryMock
            .Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(record));
        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(new DeleteMedicalRecordCommand(record.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenExistingRecord_WhenHandling_ThenRecordIsDeleted()
    {
        var record = TestDataBuilder.CreateRecord();
        var command = new DeleteMedicalRecordCommand(record.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(record));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenNonExistentRecord_WhenHandling_ThenReturnsNotFound()
    {
        var recordId = Guid.NewGuid();
        var command = new DeleteMedicalRecordCommand(recordId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(recordId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordAggregate>(Error.NotFound("MedicalRecord", recordId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenRepositoryDeleteFails_WhenHandling_ThenReturnsFailureAndDoesNotSave()
    {
        var record = TestDataBuilder.CreateRecord();
        var failure = Error.Conflict("Delete failed");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(record));
        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(failure));

        var result = await _handler.HandleAsync(new DeleteMedicalRecordCommand(record.Id), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(failure.Code);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
