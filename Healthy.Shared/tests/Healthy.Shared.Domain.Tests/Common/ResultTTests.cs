using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Shared.Domain.Tests.Common;

public class ResultTTests
{
    [Fact]
    public void GivenSuccessResult_WhenAccessingValue_ThenValueIsReturned()
    {
        var expectedValue = "test value";
        var result = Result.Success(expectedValue);
        var value = result.Value;
        value.ShouldBe(expectedValue);
    }

    [Fact]
    public void GivenFailureResult_WhenAccessingValue_ThenInvalidOperationExceptionIsThrown()
    {
        var error = Error.Validation("Test error");
        var result = Result.Failure<string>(error);
        Should.Throw<InvalidOperationException>(() => _ = result.Value)
            .Message.ShouldContain("Cannot access value of a failed result");
    }

    [Fact]
    public void GivenSuccessResult_WhenMapping_ThenMappedValueIsReturned()
    {
        var result = Result.Success(10);
        var mappedResult = result.Map(x => x * 2);
        mappedResult.IsSuccess.ShouldBeTrue();
        mappedResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenFailureResult_WhenMapping_ThenErrorIsPreserved()
    {
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);
        var mappedResult = result.Map(x => x * 2);
        mappedResult.IsSuccess.ShouldBeFalse();
        mappedResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessResult_WhenBinding_ThenBoundResultIsReturned()
    {
        var result = Result.Success(10);
        var boundResult = result.Bind(x => Result.Success(x * 2));
        boundResult.IsSuccess.ShouldBeTrue();
        boundResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenSuccessResult_WhenBindingToFailure_ThenFailureResultIsReturned()
    {
        var result = Result.Success(10);
        var error = Error.Validation("Invalid value");
        var boundResult = result.Bind(x => Result.Failure<int>(error));
        boundResult.IsSuccess.ShouldBeFalse();
        boundResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenFailureResult_WhenBinding_ThenErrorIsPreserved()
    {
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);
        var boundResult = result.Bind(x => Result.Success(x * 2));
        boundResult.IsSuccess.ShouldBeFalse();
        boundResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessResult_WhenOnSuccess_ThenActionIsExecuted()
    {
        var result = Result.Success(42);
        var executed = false;
        var returnedResult = result.OnSuccess(x => executed = true);
        executed.ShouldBeTrue();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenOnSuccess_ThenActionIsNotExecuted()
    {
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);
        var executed = false;
        var returnedResult = result.OnSuccess(x => executed = true);
        executed.ShouldBeFalse();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenOnFailure_ThenActionIsExecuted()
    {
        var error = Error.NotFound("Item", 1);
        var result = Result.Failure<int>(error);
        Error? capturedError = null;
        var returnedResult = result.OnFailure(e => capturedError = e);
        capturedError.ShouldBe(error);
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenSuccessResult_WhenOnFailure_ThenActionIsNotExecuted()
    {
        var result = Result.Success(42);
        Error? capturedError = null;
        var returnedResult = result.OnFailure(e => capturedError = e);
        capturedError.ShouldBeNull();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenSuccessResult_WhenThenWithFunc_ThenBoundResultIsReturned()
    {
        var result = Result.Success(10);
        var thenResult = result.Then(x => Result.Success(x * 2));
        thenResult.IsSuccess.ShouldBeTrue();
        thenResult.Value.ShouldBe(20);
    }

    [Fact]
    public void GivenSuccessResult_WhenThenWithAction_ThenActionIsExecuted()
    {
        var result = Result.Success(42);
        var executed = false;
        var returnedResult = result.Then(x => executed = true);
        executed.ShouldBeTrue();
        returnedResult.ShouldBe(result);
    }

    [Fact]
    public void GivenFailureResult_WhenThenWithFunc_ThenErrorIsPreserved()
    {
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);
        var thenResult = result.Then(x => Result.Success(x * 2));
        thenResult.IsSuccess.ShouldBeFalse();
        thenResult.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenFailureResult_WhenThenWithAction_ThenActionIsNotExecuted()
    {
        var error = Error.Validation("Test error");
        var result = Result.Failure<int>(error);
        var executed = false;
        var returnedResult = result.Then(x => executed = true);
        executed.ShouldBeFalse();
        returnedResult.ShouldBe(result);
    }
}
