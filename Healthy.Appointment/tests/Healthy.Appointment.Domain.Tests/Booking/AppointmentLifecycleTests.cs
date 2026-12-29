using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Domain.Common;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Domain.Tests.Booking;

/// <summary>Cycle de vie du rendez-vous de la plateforme (spécifications § 3, RG-041) : transitions permises et refusées, événements de domaine, délai d'annulation gratuite (RG-036).</summary>
public sealed class AppointmentLifecycleTests
{
    private static readonly DateTime Now = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    private static AppointmentAggregate Booked(Guid? patient = null, Guid? bookedBy = null, int freeHours = 24)
    {
        var patientId = patient ?? Guid.NewGuid();
        return AppointmentAggregate.Book(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), patientId, bookedBy ?? patientId,
            Now.AddDays(3), Now.AddDays(3).AddMinutes(30), AppointmentPaymentMode.OnSite, AppointmentKind.First, 5000,
            "Consultation", "Dr Koffi", "Cabinet Plateau", freeHours, "RV-ABC234", Now).Value;
    }

    [Fact]
    public void Given_OnSitePayment_When_Booking_Then_TheAppointmentIsConfirmedAndRaisesBooked()
    {
        var appointment = Booked();

        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
        appointment.IsActive.ShouldBeTrue();
        appointment.Code.ShouldBe("RV-ABC234");
        appointment.CancellableFreeUntil.ShouldBe(appointment.Start.AddHours(-24));
        var raised = appointment.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AppointmentBookedEvent>();
        raised.AppointmentId.ShouldBe(appointment.Id);
        raised.BookedByPatientId.ShouldBe(appointment.BookedByPatientId);
    }

    [Fact]
    public void Given_ADependent_When_Booking_Then_TheAppointmentIsInTheDependentNameAndKeepsTheGuardian()
    {
        var dependent = Guid.NewGuid();
        var guardian = Guid.NewGuid();

        var appointment = Booked(dependent, guardian);

        appointment.PatientId.ShouldBe(dependent);
        appointment.BookedByPatientId.ShouldBe(guardian);
    }

    [Fact]
    public void Given_AnEndNotAfterTheStart_When_Booking_Then_TheBookingIsRefused()
    {
        var result = AppointmentAggregate.Book(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Now.AddDays(1), Now.AddDays(1), AppointmentPaymentMode.OnSite, AppointmentKind.First, 0, "Acte", "Dr", "Site", 24, "RV-ABC234", Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.invalid_slot");
    }

    [Theory]
    [InlineData(AppointmentCancelledBy.Patient)]
    [InlineData(AppointmentCancelledBy.Establishment)]
    public void Given_AConfirmedAppointment_When_Cancelling_Then_ItIsCancelledAndRaisesCancelledWithoutTheReason(string by)
    {
        var appointment = Booked();
        appointment.ClearDomainEvents();

        var result = appointment.Cancel(by, "texte libre du patient", Now);

        result.IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        appointment.CancelledBy.ShouldBe(by);
        appointment.CancellationReason.ShouldBe("texte libre du patient");
        appointment.IsActive.ShouldBeFalse();
        var raised = appointment.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AppointmentCancelledEvent>();
        raised.CancelledBy.ShouldBe(by);
        // V11 : le motif reste dans l'agrégat ; l'événement de domaine ne le porte pas.
        typeof(AppointmentCancelledEvent).GetProperties().Select(p => p.Name).ShouldNotContain("Reason");
    }

    [Fact]
    public void Given_ABlankReason_When_Cancelling_Then_NoReasonIsStored()
    {
        var appointment = Booked();

        appointment.Cancel(AppointmentCancelledBy.Patient, "   ", Now).IsSuccess.ShouldBeTrue();

        appointment.CancellationReason.ShouldBeNull();
    }

    [Fact]
    public void Given_AReasonOver500Characters_When_Cancelling_Then_TheCancellationIsRefused()
    {
        var appointment = Booked();

        var result = appointment.Cancel(AppointmentCancelledBy.Patient, new string('x', 501), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public void Given_AnAlreadyCancelledAppointment_When_CancellingAgain_Then_TheTransitionIsInvalid()
    {
        var appointment = Booked();
        appointment.Cancel(AppointmentCancelledBy.Patient, null, Now);

        var result = appointment.Cancel(AppointmentCancelledBy.Establishment, null, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.invalid_transition");
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
    }

    [Theory]
    [InlineData(AppointmentStatus.Arrived)]
    [InlineData(AppointmentStatus.InConsultation)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    [InlineData(AppointmentStatus.Expired)]
    public void Given_AStatusOutsideCancellation_When_CheckingTransitions_Then_CancellationIsRefused(AppointmentStatus status)
    {
        AppointmentStatusRules.CanTransition(status, AppointmentStatus.Cancelled).ShouldBeFalse();
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment, AppointmentStatus.Confirmed, true)]
    [InlineData(AppointmentStatus.PendingPayment, AppointmentStatus.Expired, true)]
    [InlineData(AppointmentStatus.PendingPayment, AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Arrived, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.NoShow, true)]
    [InlineData(AppointmentStatus.Arrived, AppointmentStatus.InConsultation, true)]
    [InlineData(AppointmentStatus.Arrived, AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.InConsultation, AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.Expired, AppointmentStatus.Confirmed, true)] // paiement tardif, créneau libre (RG-063, itération 17)
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Confirmed, false)]
    public void Given_TheStatusDiagram_When_CheckingATransition_Then_OnlyTheDrawnOnesAreAllowed(AppointmentStatus from, AppointmentStatus to, bool allowed)
    {
        AppointmentStatusRules.CanTransition(from, to).ShouldBe(allowed);
    }

    [Fact]
    public void Given_AStartedAppointment_When_Cancelling_Then_TheTransitionIsInvalid()
    {
        var appointment = Booked();

        var result = appointment.Cancel(AppointmentCancelledBy.Patient, null, appointment.Start.AddMinutes(1));

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact]
    public void Given_AConfirmedAppointment_When_Rescheduling_Then_TheIdAndCodeAreKeptAndRescheduledIsRaised()
    {
        var appointment = Booked();
        appointment.ClearDomainEvents();
        var id = appointment.Id;
        var oldStart = appointment.Start;
        var newSite = Guid.NewGuid();
        var newStart = Now.AddDays(5);

        var result = appointment.Reschedule(newSite, "Clinique Cocody", newStart, newStart.AddMinutes(30), 12, Now);

        result.IsSuccess.ShouldBeTrue();
        appointment.Id.ShouldBe(id);
        appointment.Code.ShouldBe("RV-ABC234");
        appointment.Start.ShouldBe(newStart);
        appointment.SiteId.ShouldBe(newSite);
        appointment.SiteName.ShouldBe("Clinique Cocody");
        appointment.CancellableFreeUntil.ShouldBe(newStart.AddHours(-12));
        var raised = appointment.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AppointmentRescheduledEvent>();
        raised.OldStart.ShouldBe(oldStart);
        raised.NewStart.ShouldBe(newStart);
        raised.SiteId.ShouldBe(newSite);
    }

    [Fact]
    public void Given_ACancelledAppointment_When_Rescheduling_Then_TheTransitionIsInvalid()
    {
        var appointment = Booked();
        appointment.Cancel(AppointmentCancelledBy.Patient, null, Now);

        var result = appointment.Reschedule(appointment.SiteId, "Site", Now.AddDays(5), Now.AddDays(5).AddMinutes(30), 24, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact]
    public void Given_ZeroFreeCancellationHours_When_Booking_Then_TheFreeWindowEndsAtTheStart()
    {
        Booked(freeHours: 0).CancellableFreeUntil.ShouldBe(Now.AddDays(3));
    }

    [Fact]
    public void Given_GeneratedCodes_When_Inspecting_Then_TheyUseAnUnambiguousAlphabet()
    {
        for (var i = 0; i < 200; i++)
            System.Text.RegularExpressions.Regex.IsMatch(AppointmentCode.Generate(), "^RV-[A-HJ-NP-Z2-9]{6}$").ShouldBeTrue();
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment, "pending_payment")]
    [InlineData(AppointmentStatus.InConsultation, "in_consultation")]
    [InlineData(AppointmentStatus.NoShow, "no_show")]
    [InlineData(AppointmentStatus.Confirmed, "confirmed")]
    public void Given_AStatus_When_ConvertedToTheWireName_Then_ItRoundTrips(AppointmentStatus status, string wire)
    {
        status.ToWire().ShouldBe(wire);
        AppointmentStatusRules.Parse(wire).ShouldBe(status);
    }
}
