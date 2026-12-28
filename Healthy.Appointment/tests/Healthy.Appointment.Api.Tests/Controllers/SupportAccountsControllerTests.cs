using System.Reflection;
using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.SupportListPatientAppointments;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>Contrôleur de l'assistance (D16) : paramètres transmis, codes de retour et politique.</summary>
public class SupportAccountsControllerTests
{
    private readonly Mock<IQueryHandler<SupportListPatientAppointmentsQuery, Result<PagedSupportAppointmentsResponse>>> _handler = new();

    private void Returns(Result<PagedSupportAppointmentsResponse> result) =>
        _handler.Setup(h => h.HandleAsync(It.IsAny<SupportListPatientAppointmentsQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

    [Fact]
    public async Task Given_AKnownAccount_When_Listing_Then_200WithThePageAsked()
    {
        var patient = Guid.NewGuid();
        var page = new PagedSupportAppointmentsResponse([], 2, 5, 7);
        Returns(Result.Success(page));

        var response = await new SupportAccountsController().ListAppointments(_handler.Object, patient, CancellationToken.None, 2, 5);

        response.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(page);
        _handler.Verify(h => h.HandleAsync(new SupportListPatientAppointmentsQuery(patient, 2, 5), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_AnUnknownAccount_When_Listing_Then_404()
    {
        Returns(Result.Failure<PagedSupportAppointmentsResponse>(BookingErrors.PatientNotFound()));

        var response = await new SupportAccountsController().ListAppointments(_handler.Object, Guid.NewGuid(), CancellationToken.None);

        response.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Given_TheRoute_When_ReadingItsPolicy_Then_ItIsReservedToTheSupport() =>
        typeof(SupportAccountsController).GetMethod(nameof(SupportAccountsController.ListAppointments))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.ShouldBe(Policies.SupportAccounts);
}
