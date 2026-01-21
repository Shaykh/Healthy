using Healthy.Appointment.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Common;

public class ResultTests
{
    [Fact]
    public void GivenSuccessFactory_WhenCreatingResult_ThenResultIsSuccess()
    {
        // Arrange & Act
        var result = Result.Success();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void GivenFailureFactory_WhenCreatingResult_ThenResultIsFailure()
    {
        // Arrange
        var error = Error.Validation("Test error");

        // Act
        var result = Result.Failure(error);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenError_WhenImplicitlyConvertingToResult_ThenFailureResultIsReturned()
    {
        // Arrange
        var error = Error.NotFound("Entity", Guid.NewGuid());

        // Act
        Result result = error;

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenSuccessFactoryWithValue_WhenCreatingResultOfT_ThenResultIsSuccess()
    {
        // Arrange
        var value = "test value";

        // Act
        var result = Result.Success(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Value.ShouldBe(value);
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void GivenFailureFactoryWithValue_WhenCreatingResultOfT_ThenResultIsFailure()
    {
        // Arrange
        var error = Error.Conflict("Test conflict");

        // Act
        var result = Result.Failure<string>(error);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }

    [Fact]
    public void GivenValue_WhenImplicitlyConvertingToResultOfT_ThenSuccessResultIsReturned()
    {
        // Arrange
        var value = 42;

        // Act
        Result<int> result = value;

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(value);
    }

    [Fact]
    public void GivenError_WhenImplicitlyConvertingToResultOfT_ThenFailureResultIsReturned()
    {
        // Arrange
        var error = Error.Validation("Test validation");

        // Act
        Result<int> result = error;

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(error);
    }
}
