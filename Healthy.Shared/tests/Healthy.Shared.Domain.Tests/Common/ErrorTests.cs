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
    public void GivenAnError_WhenAnExtensionIsAdded_ThenTheCopyCarriesItAndTheOriginalIsUnchanged()
    {
        var error = Error.Validation("staff.missing_document", "x");

        var extended = error.WithExtension("missingDocuments", new[] { "diploma" });

        extended.Extensions["missingDocuments"].ShouldBe(new[] { "diploma" });
        extended.Code.ShouldBe("staff.missing_document");
        error.Extensions.ShouldBeEmpty();
    }

    [Fact]
    public void GivenEntityAndId_WhenCreatingNotFoundError_ThenCorrectErrorIsReturned()
    {
        var entity = "Patient";
        var id = Guid.NewGuid();
        var error = Error.NotFound(entity, id);
        error.Category.ShouldBe(ErrorCategory.NotFound);
        error.Code.ShouldBe("patient.not_found");
        error.Message.ShouldContain(entity);
        error.Message.ShouldContain(id.ToString());
    }

    [Theory]
    [InlineData("Patient", "patient.not_found")]
    [InlineData("MedicalRecord", "medical_record.not_found")]
    [InlineData("InventoryItem", "inventory_item.not_found")]
    [InlineData("Staff", "staff.not_found")]
    public void GivenEntityName_WhenCreatingNotFoundError_ThenCodeIsSnakeCase(string entity, string expectedCode)
    {
        Error.NotFound(entity, 1).Code.ShouldBe(expectedCode);
    }

    [Fact]
    public void GivenExplicitCode_WhenCreatingNotFoundError_ThenCodeIsKept()
    {
        var error = Error.NotFound("appointment.slot_not_found", "Slot", 7);
        error.Code.ShouldBe("appointment.slot_not_found");
        error.Category.ShouldBe(ErrorCategory.NotFound);
        error.Message.ShouldBe("Slot with ID 7 was not found.");
    }

    [Fact]
    public void GivenMessage_WhenCreatingConflictError_ThenCorrectErrorIsReturned()
    {
        var message = "Resource already exists";
        var error = Error.Conflict(message);
        error.Code.ShouldBe("common.conflict");
        error.Category.ShouldBe(ErrorCategory.Conflict);
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingDuplicateError_ThenCorrectErrorIsReturned()
    {
        var message = "Invoice already exists for this appointment";
        var error = Error.Duplicate(message);
        error.Code.ShouldBe("common.duplicate");
        error.Category.ShouldBe(ErrorCategory.Duplicate);
        error.Message.ShouldBe(message);
        error.ShouldNotBe(Error.Conflict(message));
    }

    [Fact]
    public void GivenMessage_WhenCreatingValidationError_ThenCorrectErrorIsReturned()
    {
        var message = "Invalid input data";
        var error = Error.Validation(message);
        error.Code.ShouldBe("common.validation");
        error.Category.ShouldBe(ErrorCategory.Validation);
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingInvalidOperationError_ThenCorrectErrorIsReturned()
    {
        var message = "Operation not allowed in current state";
        var error = Error.InvalidOperation(message);
        error.Code.ShouldBe("common.invalid_operation");
        error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void GivenMessage_WhenCreatingForbiddenError_ThenCommonForbiddenCodeAndForbiddenCategory()
    {
        var error = Error.Forbidden("not allowed here");
        error.Code.ShouldBe("common.forbidden");
        error.Category.ShouldBe(ErrorCategory.Forbidden);
        error.Message.ShouldBe("not allowed here");
    }

    [Fact]
    public void GivenMessage_WhenCreatingUnauthenticatedError_ThenCommonUnauthenticatedCodeAndUnauthenticatedCategory()
    {
        var error = Error.Unauthenticated("sign in first");
        error.Code.ShouldBe("common.unauthenticated");
        error.Category.ShouldBe(ErrorCategory.Unauthenticated);
        error.Message.ShouldBe("sign in first");
    }

    [Fact]
    public void GivenMessage_WhenCreatingInternalError_ThenCommonInternalCodeAndInternalCategory()
    {
        var error = Error.Internal("connection reset");
        error.Code.ShouldBe("common.internal");
        error.Category.ShouldBe(ErrorCategory.Internal);
        error.Message.ShouldBe("connection reset");
    }

    [Fact]
    public void GivenExplicitCode_WhenCreatingErrors_ThenCodeIsKeptAndCategoryMatchesTheFactory()
    {
        Error.Conflict("appointment.slot_unavailable", "taken").ShouldBe(new Error("appointment.slot_unavailable", "taken", ErrorCategory.Conflict));
        Error.Duplicate("billing.invoice_exists", "dup").Category.ShouldBe(ErrorCategory.Duplicate);
        Error.Validation("patient.invalid_email", "bad").Category.ShouldBe(ErrorCategory.Validation);
        Error.InvalidOperation("appointment.already_cancelled", "no").Category.ShouldBe(ErrorCategory.InvalidOperation);
        Error.Forbidden("establishment.not_member", "no").Category.ShouldBe(ErrorCategory.Forbidden);
        Error.Unauthenticated("auth.token_expired", "expired").Category.ShouldBe(ErrorCategory.Unauthenticated);
        Error.Internal("storage.unavailable", "down").Category.ShouldBe(ErrorCategory.Internal);
    }

    [Fact]
    public void GivenString_WhenImplicitlyConvertingToError_ThenInternalErrorIsReturned()
    {
        var message = "An error occurred";
        Error error = message;
        error.Code.ShouldBe("common.internal");
        error.Category.ShouldBe(ErrorCategory.Internal);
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
