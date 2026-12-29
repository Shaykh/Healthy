using Healthy.Payment.Api.Controllers;
using Healthy.Payment.Application.Commands.ReceivePaymentNotification;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Xunit;

namespace Healthy.Payment.Api.Tests.Controllers;

public class PaymentWebhooksControllerTests
{
    private sealed class Handler : ICommandHandler<ReceivePaymentNotificationCommand, Result>
    {
        public ReceivePaymentNotificationCommand? Received { get; private set; }

        public Task<Result> HandleAsync(ReceivePaymentNotificationCommand command, CancellationToken cancellationToken)
        {
            Received = command;
            return Task.FromResult(Result.Success());
        }
    }

    private static PaymentWebhooksController Controller(byte[] body, bool announceLength)
    {
        var http = new DefaultHttpContext();
        http.Request.Body = new MemoryStream(body);
        if (announceLength)
            http.Request.ContentLength = body.Length;
        return new PaymentWebhooksController { ControllerContext = new ControllerContext { HttpContext = http } };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_BodyOverTheLimit_When_Received_Then_413AndTheHandlerIsNotCalled(bool announceLength)
    {
        var handler = new Handler();
        var controller = Controller(new byte[PaymentWebhooksController.MaxBodySize + 1], announceLength);

        var result = await controller.Receive(handler, "simulator", "s", "1", CancellationToken.None);

        result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status413PayloadTooLarge);
        handler.Received.ShouldBeNull();
    }

    [Fact]
    public async Task Given_BodyAtTheLimit_When_Received_Then_TheRawBytesReachTheHandler()
    {
        var handler = new Handler();
        var body = Enumerable.Range(0, PaymentWebhooksController.MaxBodySize).Select(i => (byte)i).ToArray();

        var result = await Controller(body, announceLength: false).Receive(handler, "simulator", "s", "1", CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
        handler.Received!.Body.ShouldBe(body);
    }
}
