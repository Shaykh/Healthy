using Healthy.Compliance.Application.Commands.UploadVerificationDocument;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Commands;

public sealed class UploadVerificationDocumentCommandValidatorTests
{
    private readonly UploadVerificationDocumentCommandValidator _validator = new();

    [Fact]
    public void Given_ValidCommand_When_Validating_Then_Valid() =>
        _validator.Validate(new UploadVerificationDocumentCommand("diploma", Guid.NewGuid(), "a.pdf", 10, new MemoryStream([1]))).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("passport", "a.pdf")]
    [InlineData("diploma", "")]
    public void Given_InvalidKindOrName_When_Validating_Then_Invalid(string kind, string name) =>
        _validator.Validate(new UploadVerificationDocumentCommand(kind, Guid.NewGuid(), name, 10, new MemoryStream([1]))).IsValid.ShouldBeFalse();

    [Fact]
    public void Given_EmptySubject_When_Validating_Then_Invalid() =>
        _validator.Validate(new UploadVerificationDocumentCommand("diploma", Guid.Empty, "a.pdf", 10, new MemoryStream([1]))).IsValid.ShouldBeFalse();
}
