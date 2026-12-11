using Healthy.Compliance.Api.Controllers;
using Healthy.Compliance.Application.Commands.UploadVerificationDocument;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;
using Healthy.Compliance.Application.Queries.ListVerificationDocuments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Compliance.Api.Tests.Controllers;

public sealed class DocumentsControllerTests
{
    private readonly DocumentsController _controller = new();

    [Fact]
    public async Task Given_NoFile_When_Uploading_Then_BadRequestWithAStableCode()
    {
        var handler = new Mock<ICommandHandler<UploadVerificationDocumentCommand, Result<DocumentResponse>>>();

        var result = await _controller.Upload(handler.Object, new DocumentUploadForm { Kind = "diploma", SubjectId = Guid.NewGuid() }, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        handler.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_OutOfScopeLink_When_Getting_Then_NotFound()
    {
        var handler = new Mock<IQueryHandler<GetVerificationDocumentLinkQuery, Result<DocumentLinkResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetVerificationDocumentLinkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DocumentLinkResponse>(Error.NotFound("compliance.document_not_found", "Document", Guid.Empty)));

        var result = await _controller.GetLink(handler.Object, Guid.NewGuid(), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Documents_When_Listing_Then_Ok()
    {
        var handler = new Mock<IQueryHandler<ListVerificationDocumentsQuery, Result<IReadOnlyList<DocumentResponse>>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<ListVerificationDocumentsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<DocumentResponse>>([]));

        var result = await _controller.List(handler.Object, Guid.NewGuid(), CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>().StatusCode.ShouldBe(StatusCodes.Status200OK);
    }
}
