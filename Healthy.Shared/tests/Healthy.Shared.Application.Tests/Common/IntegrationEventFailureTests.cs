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
    [InlineData("Conflict")]
    [InlineData("NotFound")]
    [InlineData("Validation")]
    [InlineData("Internal")]
    public void Given_NonDuplicateError_When_Classifying_Then_IsNotDuplicate(string code)
    {
        IntegrationEventFailure.IsDuplicate(new Error(code, "x")).ShouldBeFalse();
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
    [InlineData("NotFound")]
    [InlineData("Conflict")]
    [InlineData("Internal")]
    [InlineData("InvalidOperation")]
    [InlineData("Error")]
    public void Given_NonValidationError_When_ConvertingToException_Then_IsOrdinaryException(string code)
    {
        var exception = IntegrationEventFailure.ToException(new Error(code, "transient"), "Failed to create invoice");

        exception.ShouldBeOfType<InvalidOperationException>();
        exception.Message.ShouldContain(code);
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
