using Healthy.Compliance.Application.Commands.UploadVerificationDocument;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Application.Tests.Support;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Commands;

public sealed class UploadVerificationDocumentCommandHandlerTests
{
    private static readonly Guid ProfessionalId = Guid.NewGuid();
    private static readonly Guid EstablishmentId = Guid.NewGuid();
    private static readonly byte[] Pdf = "%PDF-1.7 content"u8.ToArray();

    private readonly Mock<IDocumentStore> _store = new();
    private readonly Mock<IVerificationDocumentRepository> _repository = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private UploadVerificationDocumentCommandHandler Handler(Mock<IAccessGuard> guard, Mock<ICurrentUser> user)
    {
        _repository.Setup(r => r.AddAsync(It.IsAny<VerificationDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        return new UploadVerificationDocumentCommandHandler(guard.Object, user.Object, _store.Object, _repository.Object, _dispatcher.Object, _unitOfWork.Object,
            NullLogger<UploadVerificationDocumentCommandHandler>.Instance);
    }

    private static UploadVerificationDocumentCommand Command(string kind, Guid subject, byte[]? content = null, long? length = null)
    {
        var bytes = content ?? Pdf;
        return new UploadVerificationDocumentCommand(kind, subject, "../diplome.pdf", length ?? bytes.Length, new MemoryStream(bytes));
    }

    [Fact]
    public async Task Given_ProfessionalOwnDiploma_When_Uploading_Then_StoredUnderARandomKeyAndRecorded()
    {
        var handler = Handler(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User());

        var result = await handler.HandleAsync(Command("diploma", ProfessionalId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.FileName.ShouldBe("diplome.pdf");
        result.Value.SubjectKind.ShouldBe("professional");
        string? storedKey = null;
        _store.Verify(s => s.PutAsync(It.Is<string>(k => Capture(k, ref storedKey)), It.IsAny<Stream>(), "application/pdf", It.IsAny<CancellationToken>()), Times.Once);
        storedKey!.ShouldStartWith("documents/");
        storedKey.ShouldNotContain("diplome");
        _repository.Verify(r => r.AddAsync(It.Is<VerificationDocument>(d => d.ObjectKey == storedKey && d.UploadedBy == "kc-user"), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.Verify(d => d.DispatchAsync(It.IsAny<IEnumerable<Healthy.Shared.Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static bool Capture(string key, ref string? target)
    {
        target = key;
        return true;
    }

    [Fact]
    public async Task Given_AnotherProfessionalSubject_When_Uploading_Then_OutOfScopeAndNothingStored()
    {
        var handler = Handler(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User());

        var result = await handler.HandleAsync(Command("diploma", Guid.NewGuid()), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ActiveEstablishmentAdmin_When_UploadingAuthorisation_Then_Accepted()
    {
        var handler = Handler(Fakes.Guard(activeEstablishment: EstablishmentId), Fakes.User(establishmentRoles: ["establishment_admin"]));

        var result = await handler.HandleAsync(Command("establishment_authorisation", EstablishmentId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.SubjectKind.ShouldBe("establishment");
    }

    [Fact]
    public async Task Given_ActiveEstablishmentWithoutAdminRole_When_UploadingAuthorisation_Then_OutOfScope()
    {
        var handler = Handler(Fakes.Guard(activeEstablishment: EstablishmentId), Fakes.User(establishmentRoles: ["practitioner"]));

        var result = await handler.HandleAsync(Command("establishment_authorisation", EstablishmentId), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_AdministeredEstablishmentThatIsNotActive_When_UploadingAuthorisation_Then_OutOfScope()
    {
        var handler = Handler(Fakes.Guard(activeEstablishment: Guid.NewGuid()), Fakes.User(establishmentRoles: ["establishment_admin"]));

        var result = await handler.HandleAsync(Command("establishment_authorisation", EstablishmentId), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_EstablishmentIdUsedForAProfessionalKind_When_Uploading_Then_OutOfScope()
    {
        var handler = Handler(Fakes.Guard(activeEstablishment: EstablishmentId), Fakes.User(establishmentRoles: ["establishment_admin"]));

        var result = await handler.HandleAsync(Command("diploma", EstablishmentId), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_ContentThatIsNotPdfJpegOrPng_When_Uploading_Then_UnsupportedFileType()
    {
        var handler = Handler(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User());

        var result = await handler.HandleAsync(Command("diploma", ProfessionalId, [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00]), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.unsupported_file_type");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _store.Verify(s => s.PutAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_FileOverTenMegabytes_When_Uploading_Then_FileTooLarge()
    {
        var handler = Handler(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User());

        var result = await handler.HandleAsync(Command("diploma", ProfessionalId, length: DocumentFileRules.MaxSizeBytes + 1), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.file_too_large");
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_PersistenceFailureAfterStoring_When_Uploading_Then_TheOrphanObjectIsDeleted()
    {
        var handler = Handler(Fakes.Guard(selfProfessional: ProfessionalId), Fakes.User());
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));

        await Should.ThrowAsync<InvalidOperationException>(() => handler.HandleAsync(Command("diploma", ProfessionalId), CancellationToken.None));

        _store.Verify(s => s.DeleteAsync(It.Is<string>(k => k.StartsWith("documents/")), It.IsAny<CancellationToken>()), Times.Once);
    }
}
