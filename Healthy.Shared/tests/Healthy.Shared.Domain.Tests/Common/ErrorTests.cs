using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Shared.Domain.Tests.Common;

public class ErrorTests
{
    [Fact]
    public void GivenErrorNone_WhenAccessing_ThenCodeAndMessageAreEmpty()
    {
        var error = Error.None;
        error.Code.ShouldBe(string.Empty);
        error.Message.ShouldBe(string.Empty);
    }

    [Fact]
    public void GivenEntityAndId_WhenCreatingNotFoundError_ThenCorrectErrorIsReturned()
    {
        var entity = "Patient";
        var id = Guid.NewGuid();
        var error = Error.NotFound(entity, id);
        error.Code.ShouldBe("NotFound");
        error.Message.ShouldContain(entity);
        error.Message.ShouldContain(id.ToString());
    }

    [Fact]
    public void GivenMessage_WhenCreatingConflictError_ThenCorrectErrorIsReturned()
    {
        var message = "Resource already exists";
        var error = Error.Conflict(message);
        error.Code.ShouldBe("Conflict");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingDuplicateError_ThenCorrectErrorIsReturned()
    {
        var message = "Invoice already exists for this appointment";
        var error = Error.Duplicate(message);
        error.Code.ShouldBe("Duplicate");
        error.Message.ShouldBe(message);
        error.ShouldNotBe(Error.Conflict(message));
    }

    [Fact]
    public void GivenMessage_WhenCreatingValidationError_ThenCorrectErrorIsReturned()
    {
        var message = "Invalid input data";
        var error = Error.Validation(message);
        error.Code.ShouldBe("Validation");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingInvalidOperationError_ThenCorrectErrorIsReturned()
    {
        var message = "Operation not allowed in current state";
        var error = Error.InvalidOperation(message);
        error.Code.ShouldBe("InvalidOperation");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenString_WhenImplicitlyConvertingToError_ThenErrorWithDefaultCodeIsReturned()
    {
        var message = "An error occurred";
        Error error = message;
        error.Code.ShouldBe("Error");
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenTwoErrorsWithSameCodeAndMessage_WhenComparing_ThenTheyAreEqual()
    {
        var error1 = Error.Validation("Test message");
        var error2 = Error.Validation("Test message");
        error1.ShouldBe(error2);
        (error1 == error2).ShouldBeTrue();
    }

    [Fact]
    public void GivenTwoErrorsWithDifferentMessages_WhenComparing_ThenTheyAreNotEqual()
    {
        var error1 = Error.Validation("Message 1");
        var error2 = Error.Validation("Message 2");
        error1.ShouldNotBe(error2);
        (error1 != error2).ShouldBeTrue();
    }
}
