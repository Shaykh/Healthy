using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Tests.Commands.UpdateMedicalRecord;

public class UpdateMedicalRecordCommandHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateMedicalRecordCommandHandler _handler;

    public UpdateMedicalRecordCommandHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new UpdateMedicalRecordCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenRecordIsUpdatedAndReturned()
    {
        var record = TestDataBuilder.CreateRecord(title: "Original");
        var command = new UpdateMedicalRecordCommand(record.Id, "Updated Title", "Updated content", DateTime.UtcNow.Date);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(record));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Title.ShouldBe("Updated Title");
    }

    [Fact]
    public async Task GivenNonExistentRecord_WhenHandling_ThenReturnsNotFound()
    {
        var recordId = Guid.NewGuid();
        var command = new UpdateMedicalRecordCommand(recordId, "Title", "Content", DateTime.UtcNow.Date);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(recordId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordAggregate>(Error.NotFound("MedicalRecord", recordId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
