using System.Reflection;
using Healthy.Notification.Api.Controllers;
using Healthy.Notification.Application.Commands.MarkNotificationRead;
using Healthy.Notification.Application.Commands.UpdateMyNotificationPreferences;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Queries.GetMyNotificationPreferences;
using Healthy.Notification.Application.Queries.ListMyNotifications;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Api.Tests;

/// <summary>Routes <c>listMyNotifications</c>, <c>markNotificationRead</c> et préférences : traduction des résultats et politiques du contrat.</summary>
public sealed class NotificationsControllerTests
{

    [Fact]
    public async Task List_WhenSucceeding_ReturnsThePage()
    {
        var page = new PagedAppNotificationsResponse([], 2, 5, 0, 0);
        var handler = new Mock<IQueryHandler<ListMyNotificationsQuery, Result<PagedAppNotificationsResponse>>>();
        handler.Setup(h => h.HandleAsync(new ListMyNotificationsQuery(2, 5), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(page));

        var result = await new NotificationsController().List(handler.Object, 2, 5, default);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(page);
    }

    [Fact]
    public async Task MarkRead_WhenSucceeding_Returns204_AndFailureIsTranslated()
    {
        var id = Guid.NewGuid();
        var handler = new Mock<ICommandHandler<MarkNotificationReadCommand, Result>>();
        handler.Setup(h => h.HandleAsync(new MarkNotificationReadCommand(id), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var controller = new NotificationsController();

        (await controller.MarkRead(handler.Object, id, default)).ShouldBeOfType<NoContentResult>();

        handler.Setup(h => h.HandleAsync(It.IsAny<MarkNotificationReadCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("notification.not_found", "Notification", id)));
        (await controller.MarkRead(handler.Object, id, default)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Preferences_WhenReadAndWritten_ReturnTheValues()
    {
        var values = new NotificationPreferencesResponse(false, true);
        var read = new Mock<IQueryHandler<GetMyNotificationPreferencesQuery, Result<NotificationPreferencesResponse>>>();
        read.Setup(h => h.HandleAsync(It.IsAny<GetMyNotificationPreferencesQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(values));
        var write = new Mock<ICommandHandler<UpdateMyNotificationPreferencesCommand, Result<NotificationPreferencesResponse>>>();
        write.Setup(h => h.HandleAsync(new UpdateMyNotificationPreferencesCommand(false, true), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(values));
        var controller = new NotificationPreferencesController();

        (await controller.Get(read.Object, default)).ShouldBeOfType<OkObjectResult>().Value.ShouldBe(values);
        (await controller.Update(write.Object, new NotificationPreferencesRequest(false, true), default)).ShouldBeOfType<OkObjectResult>().Value.ShouldBe(values);
    }

    [Fact]
    public async Task Update_WithoutBody_PassesMissingFieldsToTheHandler()
    {
        var write = new Mock<ICommandHandler<UpdateMyNotificationPreferencesCommand, Result<NotificationPreferencesResponse>>>();
        write.Setup(h => h.HandleAsync(new UpdateMyNotificationPreferencesCommand(null, null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<NotificationPreferencesResponse>(Error.Validation("notification.invalid_preferences", "missing")));

        var result = await new NotificationPreferencesController().Update(write.Object, null, default);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }

    [Theory]
    [InlineData(typeof(NotificationsController), nameof(NotificationsController.List), Policies.AuthenticatedSelf)]
    [InlineData(typeof(NotificationsController), nameof(NotificationsController.MarkRead), Policies.AuthenticatedSelf)]
    [InlineData(typeof(NotificationPreferencesController), nameof(NotificationPreferencesController.Get), Policies.PatientSelf)]
    [InlineData(typeof(NotificationPreferencesController), nameof(NotificationPreferencesController.Update), Policies.PatientSelf)]
    public void Routes_CarryThePolicyOfTheContract(Type controller, string action, string policy) =>
        controller.GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>()!.Policy.ShouldBe(policy);
}
