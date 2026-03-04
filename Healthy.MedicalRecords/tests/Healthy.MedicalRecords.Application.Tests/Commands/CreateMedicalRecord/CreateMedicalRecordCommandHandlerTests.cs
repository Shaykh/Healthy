using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.MedicalRecords.Domain.Repositories;
using Moq;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Tests.Commands.CreateMedicalRecord;

public class CreateMedicalRecordCommandHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateMedicalRecordCommandHandler _handler;

    public CreateMedicalRecordCommandHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreateMedicalRecordCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenRecordIsCreatedAndReturned()
    {
        var patientId = Guid.NewGuid();
        var recordDate = DateTime.UtcNow.Date;
        var command = new CreateMedicalRecordCommand(patientId, "Diagnosis", "Checkup", "Content", recordDate);

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MedicalRecordAggregate r, CancellationToken _) => Result.Success(r));

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.RecordType.ShouldBe("Diagnosis");
        result.Value.Title.ShouldBe("Checkup");
    }
}
