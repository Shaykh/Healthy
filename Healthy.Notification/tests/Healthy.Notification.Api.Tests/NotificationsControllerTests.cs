using Healthy.Notification.Api.Controllers;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Queries.GetNotificationById;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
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
        var handler = new Mock<IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>>>();
        handler.Setup(m => m.HandleAsync(It.IsAny<GetNotificationByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var controller = new NotificationsController();

        var result = await controller.GetById(handler.Object, response.Id, CancellationToken.None);

        var ok = result.ShouldBeOfType<OkObjectResult>();
        ok.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GetById_WhenNotFound_ReturnsNotFound()
    {
        var handler = new Mock<IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>>>();
        handler.Setup(m => m.HandleAsync(It.IsAny<GetNotificationByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<NotificationResponse>(Error.NotFound("Notification", Guid.NewGuid())));

        var controller = new NotificationsController();

        var result = await controller.GetById(handler.Object, Guid.NewGuid(), CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }
}
