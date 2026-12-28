using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence.Repositories;

/// <summary>
/// Dépôts de la réservation sur une base InMemory (itération 16) : filtres de statut et de période, portée par patient, ordre, pagination, recherche des établissements par les rendez-vous
/// eux-mêmes (D10), liste d'attente (candidats, inscription active). Les verrous et la réservation de lignes (<c>FOR UPDATE SKIP LOCKED</c>) relèvent des tests d'intégration.
/// </summary>
public sealed class BookingRepositoriesTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc);

    private readonly EstablishmentContext _accessor = new();
    private readonly AppointmentDbContext _context;
    private readonly AppointmentRepository _appointments;
    private readonly WaitlistRepository _waitlist;
    private readonly Guid _estA = Guid.NewGuid();
    private readonly Guid _estB = Guid.NewGuid();
    private readonly Guid _professional = Guid.NewGuid();
    private readonly Guid _patient = Guid.NewGuid();

    public BookingRepositoriesTests()
    {
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new AppointmentDbContext(options, _accessor);
        _appointments = new AppointmentRepository(_context);
        _waitlist = new WaitlistRepository(_context);
    }

    public void Dispose() => _context.Dispose();

    private async Task<AppointmentAggregate> AddAppointmentAsync(Guid establishment, Guid patient, Guid professional, int dayOffset, int hour = 9, string code = "RV-AAAAAA")
    {
        var start = Now.Date.AddDays(dayOffset).AddHours(hour);
        var appointment = AppointmentAggregate.Book(Guid.NewGuid(), establishment, professional, Guid.NewGuid(), Guid.NewGuid(), patient, patient, start, start.AddMinutes(30), "on_site", "first", 0, "Consultation", "Dr", "Cabinet", 24, code, Now).Value;
        await _appointments.AddAsync(appointment);
        await _context.SaveChangesAsync();
        return appointment;
    }

    /// <summary>Crée une inscription ; la date de création est posée à la construction, d'où une courte attente pour un ordre d'inscription net.</summary>
    private static async Task<WaitlistEntry> NewEntryAsync(Guid patient, Guid professional, DateTime? from, DateTime? to)
    {
        await Task.Delay(5);
        return WaitlistEntry.Create(patient, patient, professional, "Dr", from, to, Now).Value;
    }

    [Fact]
    public async Task Given_AppointmentsOfAPatient_When_CountingAndCheckingOverlap_Then_OnlyActiveFutureOnesOfTheProfessionalCount()
    {
        var future = await AddAppointmentAsync(_estA, _patient, _professional, 2, code: "RV-000001");
        var cancelled = await AddAppointmentAsync(_estA, _patient, _professional, 3, code: "RV-000002");
        cancelled.Cancel(AppointmentCancelledBy.Patient, null, Now);
        await AddAppointmentAsync(_estB, _patient, Guid.NewGuid(), 4, code: "RV-000003");
        await _context.SaveChangesAsync();

        (await _appointments.CountUpcomingActiveAsync(_patient, _professional, Now)).ShouldBe(1);
        (await _appointments.HasActiveOverlapAsync(_patient, future.Start.AddMinutes(10), future.End.AddMinutes(10), null)).ShouldBeTrue();
        (await _appointments.HasActiveOverlapAsync(_patient, future.Start.AddMinutes(10), future.End.AddMinutes(10), future.Id)).ShouldBeFalse();
        (await _appointments.HasActiveOverlapAsync(_patient, cancelled.Start, cancelled.End, null)).ShouldBeFalse();
        (await _appointments.GetAsync(future.Id)).ShouldBe(future);
        (await _appointments.GetAsync(Guid.NewGuid())).ShouldBeNull();
    }

    [Fact]
    public async Task Given_UpcomingAndPastAppointments_When_ListingForPatients_Then_FilteredOrderedAndPaged()
    {
        var dependent = Guid.NewGuid();
        var a = await AddAppointmentAsync(_estA, _patient, _professional, 3, code: "RV-000001");
        var b = await AddAppointmentAsync(_estB, dependent, _professional, 1, code: "RV-000002");
        var past = await AddAppointmentAsync(_estA, _patient, _professional, -2, code: "RV-000003");
        var cancelled = await AddAppointmentAsync(_estA, _patient, _professional, 5, code: "RV-000004");
        cancelled.Cancel(AppointmentCancelledBy.Patient, null, Now);
        await AddAppointmentAsync(_estA, Guid.NewGuid(), _professional, 2, code: "RV-000005"); // un tiers
        await _context.SaveChangesAsync();

        var upcoming = await _appointments.ListForPatientsAsync([_patient, dependent], true, Now, 1, 10);
        upcoming.Items.Select(x => x.Id).ShouldBe([b.Id, a.Id]);
        upcoming.TotalCount.ShouldBe(2);

        var history = await _appointments.ListForPatientsAsync([_patient, dependent], false, Now, 1, 10);
        history.Items.Select(x => x.Id).ShouldBe([cancelled.Id, past.Id]);

        var secondPage = await _appointments.ListForPatientsAsync([_patient, dependent], true, Now, 2, 1);
        secondPage.Items.Select(x => x.Id).ShouldBe([a.Id]);
        secondPage.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ListingByRangeAndUpcoming_Then_TheActiveEstablishmentFilterAppliesButTheSystemSearchSpansAll()
    {
        var other = Guid.NewGuid();
        var inA = await AddAppointmentAsync(_estA, _patient, _professional, 2, 9, "RV-000001");
        var inB = await AddAppointmentAsync(_estB, _patient, _professional, 3, 9, "RV-000002");
        await AddAppointmentAsync(_estA, _patient, other, 2, 11, "RV-000003");
        var gone = await AddAppointmentAsync(Guid.NewGuid(), _patient, _professional, 4, 9, "RV-000004");
        gone.Cancel(AppointmentCancelledBy.Establishment, null, Now);
        await _context.SaveChangesAsync();

        using (_accessor.Use(_estA))
        {
            var range = await _appointments.ListByRangeAsync(null, Now, Now.AddDays(10));
            range.Select(x => x.Id).ShouldNotContain(inB.Id);
            range.Count.ShouldBe(2);
            (await _appointments.ListByRangeAsync([_professional], Now, Now.AddDays(10))).Select(x => x.Id).ShouldBe([inA.Id]);
            (await _appointments.ListUpcomingActiveAsync(_professional, Now)).Select(x => x.Id).ShouldBe([inA.Id]);
            (await _appointments.ListUpcomingActiveAsync(null, Now)).Count.ShouldBe(2);
        }

        // D10 : les établissements d'un praticien viennent de ses rendez-vous actifs à venir, pas des plages ; un rendez-vous annulé n'en fait pas partie.
        var establishments = await _appointments.ListEstablishmentsWithUpcomingActiveAsync(_professional, Now);
        establishments.OrderBy(x => x).ShouldBe(new[] { _estA, _estB }.OrderBy(x => x));
        (await _appointments.ListEstablishmentsWithUpcomingActiveAsync(Guid.NewGuid(), Now)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_WaitlistEntries_When_ListingCandidates_Then_ActiveMatchingWindowAndWithoutOfferOnTheSlotInRegistrationOrder()
    {
        var slotStart = Now.AddDays(3);
        var slotId = Guid.NewGuid();
        var first = await NewEntryAsync(_patient, _professional, null, null);
        var second = await NewEntryAsync(Guid.NewGuid(), _professional, slotStart.AddDays(-1), slotStart.AddDays(1));
        var outside = await NewEntryAsync(Guid.NewGuid(), _professional, slotStart.AddDays(2), slotStart.AddDays(4));
        var offered = await NewEntryAsync(Guid.NewGuid(), _professional, null, null);
        var otherProfessional = await NewEntryAsync(Guid.NewGuid(), Guid.NewGuid(), null, null);
        foreach (var entry in new[] { first, second, outside, offered, otherProfessional })
            await _waitlist.AddAsync(entry);
        var offer = WaitlistOffer.Create(offered, _estA, Guid.NewGuid(), Guid.NewGuid(), "Consultation", "Cabinet", slotStart, slotStart.AddMinutes(30), slotId, Now);
        await _waitlist.AddOfferAsync(offer);
        await _context.SaveChangesAsync();

        (await _waitlist.ListCandidatesAsync(_professional, slotStart, slotId, Guid.Empty, Now)).Select(e => e.Id).ShouldBe([first.Id, second.Id]);
        (await _waitlist.ListCandidatesAsync(_professional, slotStart, slotId, Guid.NewGuid(), Now)).Select(e => e.Id).ShouldContain(offered.Id); // nouvelle libération
        (await _waitlist.GetEntryAsync(first.Id)).ShouldBe(first);
        (await _waitlist.GetOfferAsync(offer.Id)).ShouldBe(offer);
        (await _waitlist.GetOfferAsync(Guid.NewGuid())).ShouldBeNull();
        (await _waitlist.GetActiveEntryAsync(_patient, _professional, Now)).ShouldBe(first);
        (await _waitlist.GetActiveEntryAsync(_patient, Guid.NewGuid(), Now)).ShouldBeNull();
        (await _waitlist.ListActiveEntriesAsync([_patient, second.PatientId], Now)).Select(e => e.Id).ShouldBe([second.Id, first.Id]); // plus récent d'abord
    }

    [Fact]
    public async Task Given_Listings_When_ReadingAndAdding_Then_ByKindAndTarget()
    {
        var listings = new ListingRepository(_context);
        await listings.AddAsync(new ListingEntry { Kind = ListingEntry.ProfessionalKind, TargetId = _professional, DisplayName = "Dr", Published = true, LastEventAt = Now });
        await _context.SaveChangesAsync();

        (await listings.GetAsync(ListingEntry.ProfessionalKind, _professional))!.Published.ShouldBeTrue();
        (await listings.GetAsync(ListingEntry.EstablishmentKind, _professional)).ShouldBeNull();
    }

    [Fact]
    public async Task Given_TheGate_When_RunningWork_Then_ItRunsInsideATransactionAndRetunsItsCount()
    {
        var gate = new WaitlistOfferGate(_context);
        _context.Listings.Add(new ListingEntry { Kind = ListingEntry.ProfessionalKind, TargetId = Guid.NewGuid(), DisplayName = "Tracked", Published = true, LastEventAt = Now });

        var processed = await gate.RunAsync(_ =>
        {
            _context.ChangeTracker.Entries().ShouldBeEmpty(); // l'état suivi d'une tentative précédente est écarté
            return Task.FromResult(7);
        });

        processed.ShouldBe(7);
    }
}
