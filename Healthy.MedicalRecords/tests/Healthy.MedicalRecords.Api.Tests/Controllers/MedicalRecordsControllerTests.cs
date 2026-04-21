using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using Healthy.MedicalRecords.Api.Controllers;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using System.Net;

namespace Healthy.MedicalRecords.Api.Tests.Controllers;

public class MedicalRecordsControllerTests
{
    private readonly Mock<IMediator> _mediatorMock;
    private readonly MedicalRecordsController _controller;

    public MedicalRecordsControllerTests()
    {
        _mediatorMock = new Mock<IMediator>();
        _controller = new MedicalRecordsController(_mediatorMock.Object);
    }

    [Fact]
    public async Task GivenValidId_WhenGettingById_ThenReturnsOkWithRecord()
    {
        var id = Guid.NewGuid();
        var response = new MedicalRecordResponse
        {
            Id = id,
            PatientId = Guid.NewGuid(),
            RecordType = "Diagnosis",
            Title = "Checkup",
            Content = "Content",
            RecordDate = DateTime.UtcNow.Date
        };

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.GetById(id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.NotFound("MedicalRecord", id)));

        var result = await _controller.GetById(id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenPatientIdAndParams_WhenGettingByPatientId_ThenSendsCorrectQuery()
    {
        var patientId = Guid.NewGuid();
        var listResponse = PagedResult<MedicalRecordResponse>.Create([], 2, 10, 0);

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordsByPatientIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetByPatientId(patientId, "Diagnosis", 2, 10, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _mediatorMock.Verify(m => m.Send(
            It.Is<GetMedicalRecordsByPatientIdQuery>(q => q.PatientId == patientId && q.RecordType == "Diagnosis" && q.Page == 2 && q.PageSize == 10),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenValidRequest_WhenCreating_ThenReturnsCreated()
    {
        var response = new MedicalRecordResponse
        {
            Id = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            RecordType = "Treatment",
            Title = "Title",
            Content = "Content",
            RecordDate = DateTime.UtcNow.Date
        };

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Create(new CreateMedicalRecordRequest
        {
            PatientId = response.PatientId,
            RecordType = "Treatment",
            Title = "Title",
            Content = "Content",
            RecordDate = response.RecordDate
        }, CancellationToken.None);

        result.ShouldBeOfType<CreatedAtActionResult>();
        (result as CreatedAtActionResult)!.StatusCode.ShouldBe((int)HttpStatusCode.Created);
    }

    [Fact]
    public async Task GivenValidationErrorOnCreate_WhenCreating_ThenReturnsBadRequest()
    {
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.Validation("Title is required.")));

        var result = await _controller.Create(new CreateMedicalRecordRequest
        {
            PatientId = Guid.NewGuid(),
            RecordType = "Diagnosis",
            Title = "",
            Content = "Content",
            RecordDate = DateTime.UtcNow.Date
        }, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenValidRequest_WhenUpdating_ThenReturnsOk()
    {
        var id = Guid.NewGuid();
        var response = new MedicalRecordResponse
        {
            Id = id,
            PatientId = Guid.NewGuid(),
            RecordType = "Diagnosis",
            Title = "Updated",
            Content = "Updated content",
            RecordDate = DateTime.UtcNow.Date
        };

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UpdateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Update(id, new UpdateMedicalRecordRequest
        {
            Title = "Updated",
            Content = "Updated content",
            RecordDate = DateTime.UtcNow.Date
        }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenUpdating_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UpdateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.NotFound("MedicalRecord", id)));

        var result = await _controller.Update(id, new UpdateMedicalRecordRequest
        {
            Title = "Title",
            Content = "Content",
            RecordDate = DateTime.UtcNow.Date
        }, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenExistingId_WhenDeleting_ThenReturnsNoContent()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<DeleteMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _controller.Delete(id, CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task GivenNonExistentId_WhenDeleting_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<DeleteMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("MedicalRecord", id)));

        var result = await _controller.Delete(id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.Validation("Validation failed")));

        var result = await _controller.GetById(id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.InvalidOperation("Invalid operation")));

        var result = await _controller.GetById(id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        var id = Guid.NewGuid();
        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetMedicalRecordByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(new Error("Unknown", "Unknown error")));

        var result = await _controller.GetById(id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
    }
}
