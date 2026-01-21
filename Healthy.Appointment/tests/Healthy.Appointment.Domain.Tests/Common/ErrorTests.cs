using Healthy.Appointment.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Common;

public class ErrorTests
{
    [Fact]
    public void GivenErrorNone_WhenAccessing_ThenCodeAndMessageAreEmpty()
    {
        // Arrange & Act
        var error = Error.None;

        // Assert
        error.Code.ShouldBe(string.Empty);
        error.Message.ShouldBe(string.Empty);
    }

    [Fact]
    public void GivenEntityAndId_WhenCreatingNotFoundError_ThenCorrectErrorIsReturned()
    {
        // Arrange
        var entity = "Patient";
        var id = Guid.NewGuid();

        // Act
        var error = Error.NotFound(entity, id);

        // Assert
        error.Code.ShouldBe("NotFound");
        error.Message.ShouldContain(entity);
        error.Message.ShouldContain(id.ToString());
    }

    [Fact]
    public void GivenMessage_WhenCreatingConflictError_ThenCorrectErrorIsReturned()
    {
        // Arrange
        var message = "Resource already exists";

        // Act
        var error = Error.Conflict(message);

        // Assert
        error.Code.ShouldBe("Conflict");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingValidationError_ThenCorrectErrorIsReturned()
    {
        // Arrange
        var message = "Invalid input data";

        // Act
        var error = Error.Validation(message);

        // Assert
        error.Code.ShouldBe("Validation");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingInvalidOperationError_ThenCorrectErrorIsReturned()
    {
        // Arrange
        var message = "Operation not allowed in current state";

        // Act
        var error = Error.InvalidOperation(message);

        // Assert
        error.Code.ShouldBe("InvalidOperation");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenString_WhenImplicitlyConvertingToError_ThenErrorWithDefaultCodeIsReturned()
    {
        // Arrange
        var message = "An error occurred";

        // Act
        Error error = message;

        // Assert
        error.Code.ShouldBe("Error");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenTwoErrorsWithSameCodeAndMessage_WhenComparing_ThenTheyAreEqual()
    {
        // Arrange
        var error1 = Error.Validation("Test message");
        var error2 = Error.Validation("Test message");

        // Act & Assert
        error1.ShouldBe(error2);
        (error1 == error2).ShouldBeTrue();
    }

    [Fact]
    public void GivenTwoErrorsWithDifferentMessages_WhenComparing_ThenTheyAreNotEqual()
    {
        // Arrange
        var error1 = Error.Validation("Message 1");
        var error2 = Error.Validation("Message 2");

        // Act & Assert
        error1.ShouldNotBe(error2);
        (error1 != error2).ShouldBeTrue();
    }
}
