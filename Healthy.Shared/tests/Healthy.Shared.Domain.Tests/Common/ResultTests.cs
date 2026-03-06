using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Shared.Domain.Tests.Common;

public class ResultTests
{
    [Fact]
    public void GivenSuccessFactory_WhenCreatingResult_ThenResultIsSuccess()
    {
        var result = Result.Success();
        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void GivenFailureFactory_WhenCreatingResult_ThenResultIsFailure()
    {
        var error = Error.Validation("Test error");
        var result = Result.Failure(error);
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenError_WhenImplicitlyConvertingToResult_ThenFailureResultIsReturned()
    {
        var error = Error.NotFound("Entity", Guid.NewGuid());
        Result result = error;
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessFactoryWithValue_WhenCreatingResultOfT_ThenResultIsSuccess()
    {
        var value = "test value";
        var result = Result.Success(value);
        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Value.ShouldBe(value);
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void GivenFailureFactoryWithValue_WhenCreatingResultOfT_ThenResultIsFailure()
    {
        var error = Error.Conflict("Test conflict");
        var result = Result.Failure<string>(error);
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenValue_WhenImplicitlyConvertingToResultOfT_ThenSuccessResultIsReturned()
    {
        var value = 42;
        Result<int> result = value;
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(value);
    }

    [Fact]
    public void GivenError_WhenImplicitlyConvertingToResultOfT_ThenFailureResultIsReturned()
    {
        var error = Error.Validation("Test validation");
        Result<int> result = error;
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenResultType_WhenFromError_ThenReturnsFailedResult()
    {
        var error = Error.Validation("FromError test");
        var result = (Result)Result.FromError(typeof(Result), error);
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenResultOfTType_WhenFromError_ThenReturnsFailedResultOfT()
    {
        var error = Error.NotFound("Item", 1);
        var result = (Result<string>)Result.FromError(typeof(Result<string>), error);
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenInvalidResponseType_WhenFromError_ThenThrowsInvalidOperationException()
    {
        var error = Error.Validation("Test");
        Should.Throw<InvalidOperationException>(() => Result.FromError(typeof(string), error))
            .Message.ShouldContain("Result or Result<T>");
    }
}
