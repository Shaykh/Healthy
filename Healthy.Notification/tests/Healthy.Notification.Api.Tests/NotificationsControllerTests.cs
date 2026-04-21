using Healthy.Notification.Api.Controllers;
using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using System.Net;
using Xunit;

namespace Healthy.Notification.Api.Tests;

public sealed class NotificationsControllerTests
{
    [Fact]
    public async Task GetById_WhenFound_ReturnsOkWithNotification()
    {
        var response = new NotificationResponse
        {
            Id = Guid.NewGuid(),
            TargetId = Guid.NewGuid(),
            TargetType = "Patient",
            Title = "Test",
            Body = "Body",
            Type = "Type",
            Source = "Source",
            OccurredAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<NotificationResponse>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var controller = new NotificationsController(mediator.Object);

        var result = await controller.GetById(response.Id, CancellationToken.None);

        var ok = result.ShouldBeOfType<OkObjectResult>();
        ok.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GetById_WhenNotFound_ReturnsNotFound()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<NotificationResponse>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<NotificationResponse>(Error.NotFound("Notification", Guid.NewGuid())));

        var controller = new NotificationsController(mediator.Object);

        var result = await controller.GetById(Guid.NewGuid(), CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }
}
