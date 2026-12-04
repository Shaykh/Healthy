using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Common;

public sealed class IntegrationEventFailureTests
{
    [Fact]
    public void Given_DuplicateError_When_Classifying_Then_IsDuplicate()
    {
        IntegrationEventFailure.IsDuplicate(Error.Duplicate("already there")).ShouldBeTrue();
    }

    [Theory]
    [InlineData(ErrorCategory.Conflict)]
    [InlineData(ErrorCategory.NotFound)]
    [InlineData(ErrorCategory.Validation)]
    [InlineData(ErrorCategory.InvalidOperation)]
    [InlineData(ErrorCategory.Forbidden)]
    [InlineData(ErrorCategory.Unauthenticated)]
    [InlineData(ErrorCategory.Internal)]
    public void Given_NonDuplicateError_When_Classifying_Then_IsNotDuplicate(ErrorCategory category)
    {
        IntegrationEventFailure.IsDuplicate(new Error("common.x", "x", category)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("common.duplicate")]
    [InlineData("billing.invoice_exists")]
    [InlineData("Conflict")]
    public void Given_DuplicateCategoryWithAnyCode_When_Classifying_Then_IsDuplicate(string code)
    {
        IntegrationEventFailure.IsDuplicate(new Error(code, "x", ErrorCategory.Duplicate)).ShouldBeTrue();
    }

    [Fact]
    public void Given_ConflictErrorWithDuplicateLikeCode_When_Classifying_Then_IsNotDuplicate()
    {
        IntegrationEventFailure.IsDuplicate(new Error("common.duplicate", "x", ErrorCategory.Conflict)).ShouldBeFalse();
    }

    [Fact]
    public void Given_ValidationError_When_ConvertingToException_Then_IsPermanent()
    {
        var exception = IntegrationEventFailure.ToException(Error.Validation("bad payload"), "Failed to create invoice");

        exception.ShouldBeOfType<PermanentIntegrationEventException>();
        exception.Message.ShouldContain("Failed to create invoice");
        exception.Message.ShouldContain("bad payload");
    }

    [Theory]
    [InlineData(ErrorCategory.NotFound)]
    [InlineData(ErrorCategory.Conflict)]
    [InlineData(ErrorCategory.Internal)]
    [InlineData(ErrorCategory.InvalidOperation)]
    [InlineData(ErrorCategory.Duplicate)]
    public void Given_NonValidationError_When_ConvertingToException_Then_IsOrdinaryException(ErrorCategory category)
    {
        var exception = IntegrationEventFailure.ToException(new Error("common.x", "transient", category), "Failed to create invoice");

        exception.ShouldBeOfType<InvalidOperationException>();
        exception.Message.ShouldContain("common.x");
    }

    [Fact]
    public void Given_ValidationCategoryWithAnyCode_When_ConvertingToException_Then_IsPermanent()
    {
        var exception = IntegrationEventFailure.ToException(new Error("patient.invalid_email", "bad", ErrorCategory.Validation), "Failed");

        exception.ShouldBeOfType<PermanentIntegrationEventException>();
    }

    [Fact]
    public void Given_ConstraintName_When_CreatingUniqueConstraintViolation_Then_ExposesIt()
    {
        var inner = new InvalidOperationException("inner");

        var exception = new UniqueConstraintViolationException("IX_Test", inner);

        exception.ConstraintName.ShouldBe("IX_Test");
        exception.InnerException.ShouldBeSameAs(inner);
    }
}
