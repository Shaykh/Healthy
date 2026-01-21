using Healthy.Appointment.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Common;

public class ResultTTests
{
    [Fact]
    public void GivenSuccessResult_WhenAccessingValue_ThenValueIsReturned()
    {
        // Arrange
        var expectedValue = "test value";
        var result = Result.Success(expectedValue);

        // Act
        var value = result.Value;

        // Assert
        value.ShouldBe(expectedValue);
    }

    [Fact]
    public void GivenFailureResult_WhenAccessingValue_ThenInvalidOperationExceptionIsThrown()
    {
        // Arrange
        var error = Error.Validation("Test error");
        var result = Result.Failure<string>(error);

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => _ = result.Value)
            .Message.ShouldContain("Cannot access value of a failed result");
    }

    [Fact]
    public void GivenSuccessResult_WhenMapping_ThenMappedValueIsReturned()
    {
        // Arrange
        var result = Result.Success(10);

        // Act
        var mappedResult = result.Map(x => x * 2);

        // Assert
        mappedResult.IsSuccess.ShouldBeTrue();
        mappedResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenFailureResult_WhenMapping_ThenErrorIsPreserved()
    {
        // Arrange
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);

        // Act
        var mappedResult = result.Map(x => x * 2);

        // Assert
        mappedResult.IsSuccess.ShouldBeFalse();
        mappedResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessResult_WhenBinding_ThenBoundResultIsReturned()
    {
        // Arrange
        var result = Result.Success(10);

        // Act
        var boundResult = result.Bind(x => Result.Success(x * 2));

        // Assert
        boundResult.IsSuccess.ShouldBeTrue();
        boundResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenSuccessResult_WhenBindingToFailure_ThenFailureResultIsReturned()
    {
        // Arrange
        var result = Result.Success(10);
        var error = Error.Validation("Invalid value");

        // Act
        var boundResult = result.Bind(x => Result.Failure<int>(error));

        // Assert
        boundResult.IsSuccess.ShouldBeFalse();
        boundResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenFailureResult_WhenBinding_ThenErrorIsPreserved()
    {
        // Arrange
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);

        // Act
        var boundResult = result.Bind(x => Result.Success(x * 2));

        // Assert
        boundResult.IsSuccess.ShouldBeFalse();
        boundResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessResult_WhenOnSuccess_ThenActionIsExecuted()
    {
        // Arrange
        var result = Result.Success(42);
        var executed = false;

        // Act
        var returnedResult = result.OnSuccess(x => executed = true);

        // Assert
        executed.ShouldBeTrue();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenOnSuccess_ThenActionIsNotExecuted()
    {
        // Arrange
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);
        var executed = false;

        // Act
        var returnedResult = result.OnSuccess(x => executed = true);

        // Assert
        executed.ShouldBeFalse();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenOnFailure_ThenActionIsExecuted()
    {
        // Arrange
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);
        Error? capturedError = null;

        // Act
        var returnedResult = result.OnFailure(e => capturedError = e);

        // Assert
        capturedError.ShouldBe(error);
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenSuccessResult_WhenOnFailure_ThenActionIsNotExecuted()
    {
        // Arrange
        var result = Result.Success(42);
        Error? capturedError = null;

        // Act
        var returnedResult = result.OnFailure(e => capturedError = e);

        // Assert
        capturedError.ShouldBeNull();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenSuccessResult_WhenThenWithFunc_ThenBoundResultIsReturned()
    {
        // Arrange
        var result = Result.Success(10);

        // Act
        var thenResult = result.Then(x => Result.Success(x * 2));

        // Assert
        thenResult.IsSuccess.ShouldBeTrue();
        thenResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenSuccessResult_WhenThenWithAction_ThenActionIsExecuted()
    {
        // Arrange
        var result = Result.Success(42);
        var executed = false;

        // Act
        var returnedResult = result.Then(x => executed = true);

        // Assert
        executed.ShouldBeTrue();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenThenWithFunc_ThenErrorIsPreserved()
    {
        // Arrange
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);

        // Act
        var thenResult = result.Then(x => Result.Success(x * 2));

        // Assert
        thenResult.IsSuccess.ShouldBeFalse();
        thenResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenFailureResult_WhenThenWithAction_ThenActionIsNotExecuted()
    {
        // Arrange
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);
        var executed = false;

        // Act
        var returnedResult = result.Then(x => executed = true);

        // Assert
        executed.ShouldBeFalse();
        returnedResult.ShouldBe(result);
    }
}
