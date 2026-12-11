using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Events;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class VerificationDocumentTests
{
    private static readonly Guid Subject = Guid.NewGuid();

    [Fact]
    public void Given_ValidProfessionalDocument_When_Creating_Then_RaisesEventWithIdentifiersOnly()
    {
        var result = VerificationDocument.Create("diploma", Subject, "diplome.pdf", "application/pdf", 2048, "documents/abc", "kc-user");

        result.IsSuccess.ShouldBeTrue();
        var document = result.Value;
        document.SubjectKind.ShouldBe(SubjectKinds.Professional);
        var raised = document.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<VerificationDocumentAddedEvent>();
        raised.DocumentId.ShouldBe(document.Id);
        raised.SubjectId.ShouldBe(Subject);
        raised.Kind.ShouldBe("diploma");
        raised.SubjectKind.ShouldBe("professional");
    }

    [Fact]
    public void Given_EstablishmentAuthorisation_When_Creating_Then_SubjectKindIsEstablishment()
    {
        var result = VerificationDocument.Create("establishment_authorisation", Subject, "autorisation.pdf", "application/pdf", 10, "documents/x", "kc-user");

        result.Value.SubjectKind.ShouldBe(SubjectKinds.Establishment);
    }

    [Fact]
    public void Given_FileOverTenMegabytes_When_Creating_Then_FileTooLarge()
    {
        var result = VerificationDocument.Create("diploma", Subject, "a.pdf", "application/pdf", DocumentFileRules.MaxSizeBytes + 1, "documents/k", "kc-user");

        result.Error.ShouldBe(ComplianceErrors.FileTooLarge);
        result.Error.Code.ShouldBe("compliance.file_too_large");
    }

    [Fact]
    public void Given_FileOfExactlyTenMegabytes_When_Creating_Then_Accepted() =>
        VerificationDocument.Create("diploma", Subject, "a.pdf", "application/pdf", DocumentFileRules.MaxSizeBytes, "documents/k", "kc-user").IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_UnknownKind_When_Creating_Then_Refused() =>
        VerificationDocument.Create("passport", Subject, "a.pdf", "application/pdf", 10, "documents/k", "kc-user").Error.Code.ShouldBe("compliance.unknown_document_kind");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Given_EmptyContent_When_Creating_Then_Refused(long size) =>
        VerificationDocument.Create("diploma", Subject, "a.pdf", "application/pdf", size, "documents/k", "kc-user").IsFailure.ShouldBeTrue();

    [Fact]
    public void Given_EmptySubject_When_Creating_Then_Refused() =>
        VerificationDocument.Create("diploma", Guid.Empty, "a.pdf", "application/pdf", 10, "documents/k", "kc-user").IsFailure.ShouldBeTrue();
}
