using System.Reflection;
using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.Commands.BookAppointment;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.JoinWaitlist;
using Healthy.Appointment.Application.Commands.LeaveWaitlist;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAppointment;
using Healthy.Appointment.Application.Queries.GetBookingConditions;
using Healthy.Appointment.Application.Queries.GetWaitlistOffer;
using Healthy.Appointment.Application.Queries.ListMyAppointments;
using Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>Tests unitaires des contrôleurs de réservation (itération 16) : liaison, codes de retour, politiques et idempotence ; les handlers sont simulés.</summary>
public class BookingControllersTests
{
    private static AppointmentResponse Sample() => new(Guid.NewGuid(), "RV-ABC234", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow, Guid.NewGuid(), "A", "P", "S", null, DateTime.UtcNow, "confirmed", "on_site", 0, null);

    private static T WithContext<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().AddApiVersioning().Services.BuildServiceProvider() } };
        return controller;
    }

    [Fact]
    public async Task Given_ValidBooking_When_Booking_Then_CreatedWithLocationAndMappedCommand()
    {
        var handler = new Mock<ICommandHandler<BookAppointmentCommand, Result<AppointmentResponse>>>();
        BookAppointmentCommand? captured = null;
        var sample = Sample();
        handler.Setup(h => h.HandleAsync(It.IsAny<BookAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .Callback<BookAppointmentCommand, CancellationToken>((c, _) => captured = c).ReturnsAsync(Result.Success(sample));
        var slot = Guid.NewGuid();

        var result = await WithContext(new AppointmentsController()).Book(handler.Object, new BookingRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, slot, null, null, "on_site", null), CancellationToken.None);

        var created = result.ShouldBeOfType<CreatedResult>();
        created.Location!.ShouldEndWith($"/appointments/{sample.Id}");
        captured!.SlotId.ShouldBe(slot);
        captured.PaymentMode.ShouldBe("on_site");
    }

    [Fact]
    public async Task Given_MissingBodyFields_When_Booking_Then_EmptyIdentifiersReachTheValidator()
    {
        var handler = new Mock<ICommandHandler<BookAppointmentCommand, Result<AppointmentResponse>>>();
        BookAppointmentCommand? captured = null;
        handler.Setup(h => h.HandleAsync(It.IsAny<BookAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .Callback<BookAppointmentCommand, CancellationToken>((c, _) => captured = c).ReturnsAsync(Result.Failure<AppointmentResponse>(Error.Validation("x.y", "bad")));

        var result = await WithContext(new AppointmentsController()).Book(handler.Object, new BookingRequest(null, null, null, null, null, null, null, null, null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        captured!.ProfessionalId.ShouldBe(Guid.Empty);
        captured.PaymentMode.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Given_NoBodyOrReason_When_Cancelling_Then_NullReasonForwarded_AndProblemMapped()
    {
        var handler = new Mock<ICommandHandler<CancelAppointmentCommand, Result<AppointmentResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<CancelAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Sample()));

        (await new AppointmentsController().Cancel(handler.Object, Guid.NewGuid(), null, CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
        handler.Verify(h => h.HandleAsync(It.Is<CancelAppointmentCommand>(c => c.Reason == null), It.IsAny<CancellationToken>()), Times.Once);

        handler.Setup(h => h.HandleAsync(It.IsAny<CancelAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<AppointmentResponse>(Error.NotFound("appointment.not_found", "Appointment", Guid.Empty)));
        (await new AppointmentsController().Cancel(handler.Object, Guid.NewGuid(), new CancellationRequest("x"), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_NoNewSlot_When_Rescheduling_Then_InvalidSlot()
    {
        var handler = new Mock<ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>>();

        var result = await new AppointmentsController().Reschedule(handler.Object, Guid.NewGuid(), new RescheduleRequest(null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        handler.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_NewSlot_When_Rescheduling_Then_Ok()
    {
        var handler = new Mock<ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<RescheduleAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Sample()));

        var result = await new AppointmentsController().Reschedule(handler.Object, Guid.NewGuid(), new RescheduleRequest(new SlotSelectionRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid())), CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Given_Waitlist_When_JoiningAndLeaving_Then_CreatedAndNoContent()
    {
        var join = new Mock<ICommandHandler<JoinWaitlistCommand, Result<WaitlistEntryResponse>>>();
        var entry = new WaitlistEntryResponse(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null, "Dr");
        join.Setup(h => h.HandleAsync(It.IsAny<JoinWaitlistCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(entry));
        var leave = new Mock<ICommandHandler<LeaveWaitlistCommand, Result>>();
        leave.Setup(h => h.HandleAsync(It.IsAny<LeaveWaitlistCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

        (await WithContext(new WaitlistController()).Join(join.Object, new WaitlistRequest(entry.ProfessionalId, null, null, null), CancellationToken.None)).ShouldBeOfType<CreatedResult>();
        (await new WaitlistController().Leave(leave.Object, entry.Id, CancellationToken.None)).ShouldBeOfType<NoContentResult>();
    }

    [Theory]
    [InlineData("nope", null, null)]
    [InlineData(null, "nope", null)]
    [InlineData(null, null, "nope")]
    public async Task Given_MalformedParameter_When_ReadingConditions_Then_InvalidSlotQuery(string? professional, string? site, string? act)
    {
        var handler = new Mock<IQueryHandler<GetBookingConditionsQuery, Result<BookingConditionsResponse>>>();

        var result = await new BookingConditionsController().Get(handler.Object, professional, site, act, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        handler.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Given_ValidParameters_When_ReadingConditions_Then_Ok()
    {
        var handler = new Mock<IQueryHandler<GetBookingConditionsQuery, Result<BookingConditionsResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetBookingConditionsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new BookingConditionsResponse(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "A", 30, 0, 0, ["on_site"], 24)));

        var result = await new BookingConditionsController().Get(handler.Object, Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Given_FailingHandlers_When_CallingAppointmentActions_Then_ProblemsAreMappedAndNothingIsCreated()
    {
        var error = BookingErrors.AppointmentNotFound(Guid.NewGuid());
        var book = new Mock<ICommandHandler<BookAppointmentCommand, Result<AppointmentResponse>>>();
        book.Setup(h => h.HandleAsync(It.IsAny<BookAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<AppointmentResponse>(error));
        var list = new Mock<IQueryHandler<ListMyAppointmentsQuery, Result<PagedAppointmentsResponse>>>();
        list.Setup(h => h.HandleAsync(It.IsAny<ListMyAppointmentsQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<PagedAppointmentsResponse>(error));
        var get = new Mock<IQueryHandler<GetAppointmentQuery, Result<AppointmentResponse>>>();
        get.SetupSequence(h => h.HandleAsync(It.IsAny<GetAppointmentQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error)).ReturnsAsync(Result.Success(Sample()));
        var cancel = new Mock<ICommandHandler<CancelAppointmentCommand, Result<AppointmentResponse>>>();
        cancel.Setup(h => h.HandleAsync(It.IsAny<CancelAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<AppointmentResponse>(error));
        var reschedule = new Mock<ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>>();
        reschedule.Setup(h => h.HandleAsync(It.IsAny<RescheduleAppointmentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<AppointmentResponse>(error));
        var controller = WithContext(new AppointmentsController());
        var slot = new SlotSelectionRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid());

        (await controller.Book(book.Object, new BookingRequest(null, null, null, null, null, null, null, null, null), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.ListMine(list.Object, "upcoming", null, 1, 20, CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.Get(get.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.Get(get.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
        (await controller.Cancel(cancel.Object, Guid.NewGuid(), new CancellationRequest("x"), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.Reschedule(reschedule.Object, Guid.NewGuid(), new RescheduleRequest(slot), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        list.Verify(h => h.HandleAsync(It.Is<ListMyAppointmentsQuery>(q => q.Scope == "upcoming" && q.Page == 1 && q.PageSize == 20), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_WaitlistHandlers_When_Reading_Then_OkOrMappedProblems()
    {
        var error = BookingErrors.AppointmentNotFound(Guid.NewGuid());
        var join = new Mock<ICommandHandler<JoinWaitlistCommand, Result<WaitlistEntryResponse>>>();
        join.Setup(h => h.HandleAsync(It.IsAny<JoinWaitlistCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<WaitlistEntryResponse>(error));
        var leave = new Mock<ICommandHandler<LeaveWaitlistCommand, Result>>();
        leave.Setup(h => h.HandleAsync(It.IsAny<LeaveWaitlistCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(error));
        var mine = new Mock<IQueryHandler<ListMyWaitlistEntriesQuery, Result<IReadOnlyList<WaitlistEntryResponse>>>>();
        mine.SetupSequence(h => h.HandleAsync(It.IsAny<ListMyWaitlistEntriesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<WaitlistEntryResponse>>([])).ReturnsAsync(Result.Failure<IReadOnlyList<WaitlistEntryResponse>>(error));
        var offer = new Mock<IQueryHandler<GetWaitlistOfferQuery, Result<WaitlistOfferResponse>>>();
        offer.Setup(h => h.HandleAsync(It.IsAny<GetWaitlistOfferQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<WaitlistOfferResponse>(error));
        var controller = WithContext(new WaitlistController());

        (await controller.Join(join.Object, new WaitlistRequest(null, null, null, null), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.Leave(leave.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.ListMine(mine.Object, null, CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
        (await controller.ListMine(mine.Object, null, CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
        (await controller.GetOffer(offer.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Given_Controllers_When_ReadingAttributes_Then_PoliciesAndIdempotenceMatchTheContract()
    {
        static string? Policy(Type type, string method) => type.GetMethod(method)!.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
        static bool Idempotent(Type type, string method) => type.GetMethod(method)!.GetCustomAttribute<IdempotentAttribute>() is not null;

        Policy(typeof(AppointmentsController), "Book").ShouldBe("POL-150");
        Policy(typeof(AppointmentsController), "ListMine").ShouldBe("POL-120");
        Policy(typeof(AppointmentsController), "Get").ShouldBe("POL-151");
        Policy(typeof(AppointmentsController), "Cancel").ShouldBe("POL-152");
        Policy(typeof(AppointmentsController), "Reschedule").ShouldBe("POL-152");
        Policy(typeof(WaitlistController), "Join").ShouldBe("POL-150");
        Policy(typeof(WaitlistController), "Leave").ShouldBe("POL-150");
        Policy(typeof(WaitlistController), "GetOffer").ShouldBe("POL-150");
        Policy(typeof(WaitlistController), "ListMine").ShouldBe("POL-120");
        typeof(BookingConditionsController).GetMethod("Get")!.GetCustomAttribute<AllowAnonymousAttribute>().ShouldNotBeNull();
        Idempotent(typeof(AppointmentsController), "Book").ShouldBeTrue();
        Idempotent(typeof(AppointmentsController), "Reschedule").ShouldBeTrue();
        Idempotent(typeof(WaitlistController), "Join").ShouldBeTrue();
    }
}
