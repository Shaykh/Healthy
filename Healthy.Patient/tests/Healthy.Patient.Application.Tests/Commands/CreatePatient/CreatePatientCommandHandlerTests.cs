using Healthy.Patient.Application.Commands.CreatePatient;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Commands.CreatePatient;

public class CreatePatientCommandHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreatePatientCommandHandler _handler;

    public CreatePatientCommandHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreatePatientCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenPatientIsCreatedAndReturned()
    {
        var firstName = "Jane";
        var lastName = "Smith";
        var dateOfBirth = new DateOnly(1985, 10, 20);
        var email = "jane@example.com";
        var command = new CreatePatientCommand(firstName, lastName, dateOfBirth, email, null);

        _repositoryMock
            .Setup(r => r.GetNextPatientNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByPatientNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PatientAggregate p, CancellationToken _) => Result.Success(p));

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.FirstName.ShouldBe(firstName);
        result.Value.LastName.ShouldBe(lastName);
        result.Value.FullName.ShouldBe($"{firstName} {lastName}");
        result.Value.DateOfBirth.ShouldBe(dateOfBirth);
        result.Value.Email.ShouldBe(email);
        result.Value.PatientNumber.ShouldNotBeNullOrEmpty();
        result.Value.PatientNumber.ShouldStartWith("PAT-");

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenGetNextPatientNumberFails_WhenHandling_ThenReturnsFailure()
    {
        var command = new CreatePatientCommand("Jane", "Smith", new DateOnly(1985, 10, 20));

        _repositoryMock
            .Setup(r => r.GetNextPatientNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int>(Error.InvalidOperation("DB error")));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenPatientNumberAlreadyExists_WhenHandling_ThenReturnsConflict()
    {
        var command = new CreatePatientCommand("Jane", "Smith", new DateOnly(1985, 10, 20));

        _repositoryMock
            .Setup(r => r.GetNextPatientNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByPatientNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenRepositoryAddFails_WhenHandling_ThenReturnsFailure()
    {
        var command = new CreatePatientCommand("Jane", "Smith", new DateOnly(1985, 10, 20));

        _repositoryMock
            .Setup(r => r.GetNextPatientNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByPatientNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientAggregate>(Error.InvalidOperation("Add failed")));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenInvalidFirstName_WhenHandling_ThenReturnsValidationError()
    {
        var command = new CreatePatientCommand("", "Smith", new DateOnly(1985, 10, 20));

        _repositoryMock
            .Setup(r => r.GetNextPatientNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
