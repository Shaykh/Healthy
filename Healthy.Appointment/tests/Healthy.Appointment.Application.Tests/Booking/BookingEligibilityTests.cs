using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.JoinWaitlist;
using Healthy.Appointment.Application.Commands.LeaveWaitlist;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>US-005 c1 (consentement de l'appelant) et US-003 c1 (profil du patient concerné) : refus après la portée et avant toute écriture.</summary>
public sealed class BookingEligibilityTests
{
    private readonly BookingWorld _w = new();

    private JoinWaitlistCommandHandler Join() => new(_w.User, _w.Guard, _w.EligibilityChecks, _w.Listings, _w.Waitlist, _w.Agenda.UnitOfWork, _w.Agenda.Clock);

    [Fact]
    public async Task Given_RevokedConsent_When_Booking_Then_ConsentRequiredAndNothingWritten()
    {
        _w.Eligibility.Revoke(_w.Patient);

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.consent_required");
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        _w.Appointments.All.ShouldBeEmpty();
        _w.Agenda.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UnknownConsent_When_Booking_Then_ConsentRequired()
    {
        _w.Eligibility.Consents.Clear();

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.consent_required");
    }

    [Fact]
    public async Task Given_GuardianWithoutConsent_When_BookingForDependent_Then_TheCallerConsentIsRequired()
    {
        _w.Eligibility.Revoke(_w.Patient);

        (await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Dependent), CancellationToken.None)).Error.Code.ShouldBe("appointment.consent_required");
    }

    [Fact]
    public async Task Given_ConsentingGuardian_When_DependentHasNoConsent_Then_Booked()
    {
        _w.Eligibility.Revoke(_w.Dependent);

        (await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Dependent), CancellationToken.None)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_IncompleteDependentProfile_When_Booking_Then_ProfileIncompleteWithFieldNames()
    {
        _w.Eligibility.Profile(_w.Dependent).MissingFields = ["gender"];

        var result = await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Dependent), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.profile_incomplete");
        result.Error.Extensions["missingFields"].ShouldBeAssignableTo<IEnumerable<string>>()!.ShouldBe(["gender"]);
        _w.Appointments.All.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UnknownProfile_When_Booking_Then_ProfileIncompleteWithoutFields()
    {
        _w.Eligibility.Profiles.Clear();

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.profile_incomplete");
        result.Error.Extensions["missingFields"].ShouldBeAssignableTo<IEnumerable<string>>()!.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Stranger_When_NeitherConsentNorProfile_Then_StillPatientNotFound()
    {
        _w.Eligibility.Consents.Clear();
        _w.Eligibility.Profiles.Clear();

        (await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Stranger), CancellationToken.None)).Error.Code.ShouldBe("appointment.patient_not_found");
        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, _w.Stranger, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.patient_not_found");
    }

    [Fact]
    public async Task Given_RevokedConsent_When_Rescheduling_Then_ConsentRequiredAndAppointmentUnchanged()
    {
        var booked = await _w.BookedAsync();
        _w.Eligibility.Revoke(_w.Patient);
        var target = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(
            new RescheduleAppointmentCommand(booked.Id, _w.Professional, _w.Site, _w.Act, target, Healthy.Appointment.Domain.Agenda.SlotId.Create(_w.Professional, _w.Site, _w.Act, target)),
            CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.consent_required");
        booked.Start.ShouldBe(_w.SlotStart);
    }

    [Fact]
    public async Task Given_RevokedConsentAndUnknownProfile_When_Cancelling_Then_Allowed()
    {
        var booked = await _w.BookedAsync();
        _w.Eligibility.Consents.Clear();
        _w.Eligibility.Profiles.Clear();

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(booked.Id, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_RevokedConsent_When_JoiningTheWaitlist_Then_ConsentRequiredButLeavingStaysPossible()
    {
        var entry = (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None)).Value;
        _w.Eligibility.Revoke(_w.Patient);

        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, _w.Dependent, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.consent_required");
        _w.Waitlist.Entries.Count.ShouldBe(1);
        var left = await new LeaveWaitlistCommandHandler(_w.User, _w.Guard, _w.Waitlist, _w.Agenda.UnitOfWork).HandleAsync(new LeaveWaitlistCommand(entry.Id), CancellationToken.None);
        left.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_IncompleteProfile_When_JoiningTheWaitlist_Then_ProfileIncomplete()
    {
        _w.Eligibility.Profile(_w.Patient).MissingFields = ["gender"];

        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.profile_incomplete");
        _w.Waitlist.Entries.ShouldBeEmpty();
    }
}
