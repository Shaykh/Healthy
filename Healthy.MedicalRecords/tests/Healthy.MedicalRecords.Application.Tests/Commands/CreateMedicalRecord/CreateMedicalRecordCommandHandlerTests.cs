using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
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

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.RecordType.ShouldBe("Diagnosis");
        result.Value.Title.ShouldBe("Checkup");
    }

    /// <summary>
    /// REV-02-005 : l'index unique compare exactement <c>'Registration'</c> ; le type « Registration » est donc normalisé (casse et espaces)
    /// pour qu'une saisie <c>registration</c> ne contourne pas la contrainte « un dossier Registration par patient ». Les autres types sont inchangés.
    /// </summary>
    [Theory]
    [InlineData("registration", "Registration")]
    [InlineData("REGISTRATION", "Registration")]
    [InlineData(" Registration ", "Registration")]
    [InlineData("Registration", "Registration")]
    [InlineData("Diagnosis", "Diagnosis")]
    [InlineData("registration-note", "registration-note")]
    public async Task Given_RecordTypeWithAnyCasing_When_Handling_Then_RegistrationTypeIsNormalized(string recordType, string expectedStoredType)
    {
        MedicalRecordAggregate? added = null;
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .Callback((MedicalRecordAggregate r, CancellationToken _) => added = r)
            .ReturnsAsync((MedicalRecordAggregate r, CancellationToken _) => Result.Success(r));
        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(
            new CreateMedicalRecordCommand(Guid.NewGuid(), recordType, "Checkup", "Content", DateTime.UtcNow.Date), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        added.ShouldNotBeNull().RecordType.ShouldBe(expectedStoredType);
    }

    private void SetupAddAndSaveFailure(Exception saveException)
    {
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<MedicalRecordAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MedicalRecordAggregate r, CancellationToken _) => Result.Success(r));
        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(saveException);
    }

    [Fact]
    public async Task GivenUniqueViolationOnRegistrationIndex_WhenHandling_ThenReturnsDuplicate()
    {
        SetupAddAndSaveFailure(new UniqueConstraintViolationException(
            "IX_MedicalRecords_PatientId_Registration_Unique", new InvalidOperationException("23505")));
        var command = new CreateMedicalRecordCommand(Guid.NewGuid(), "Registration", "Patient registered", "Content", DateTime.UtcNow.Date);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
    }

    [Fact]
    public async Task GivenUniqueViolationOnOtherConstraint_WhenHandling_ThenReturnsConflict()
    {
        SetupAddAndSaveFailure(new UniqueConstraintViolationException("PK_MedicalRecords", new InvalidOperationException("23505")));
        var command = new CreateMedicalRecordCommand(Guid.NewGuid(), "Diagnosis", "Checkup", "Content", DateTime.UtcNow.Date);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
    }

    [Fact]
    public async Task GivenOtherSaveFailure_WhenHandling_ThenExceptionIsNotSwallowed()
    {
        SetupAddAndSaveFailure(new InvalidOperationException("connection lost"));
        var command = new CreateMedicalRecordCommand(Guid.NewGuid(), "Diagnosis", "Checkup", "Content", DateTime.UtcNow.Date);

        await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(command, CancellationToken.None));
    }
}
