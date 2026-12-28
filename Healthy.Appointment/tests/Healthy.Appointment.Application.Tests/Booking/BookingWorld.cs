using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.BookAppointment;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>
/// Monde de test de la réservation (itération 16) : l'agenda de l'itération 15 (clinique et cabinet du même praticien, plage du mardi 08:00 à 12:00 en ligne, acte de 30 minutes à 5 000 XOF),
/// fiches publiées, trois patients (le patient, sa personne à charge, un tiers) et les gestionnaires réels branchés sur des fakes. Lundi 14/12/2026 06:00 UTC (Abidjan = UTC).
/// </summary>
public sealed class BookingWorld
{
    public AgendaWorld Agenda { get; } = new();
    public Guid Patient { get; } = Guid.NewGuid();
    public Guid Dependent { get; } = Guid.NewGuid();
    public Guid Stranger { get; } = Guid.NewGuid();

    public FakeAppointmentRepository Appointments { get; }
    public FakeListingRepository Listings { get; } = new();
    public FakeWaitlistRepository Waitlist { get; } = new();
    public FakeGuardianships Guardianships { get; } = new();
    public FakeBookingEligibilityRepository Eligibility { get; } = new();
    public BookingEligibility EligibilityChecks => new(Eligibility);
    public FakePatientLock PatientLock { get; } = new();
    public FakeSystemAccess SystemAccess { get; } = new();
    public CapturingLoggerFactory Loggers { get; } = new();
    public RoutingDomainEventDispatcher Dispatcher { get; }
    public WaitlistOfferService Offers { get; }
    public BookingPlanner Planner { get; }
    public ICurrentUser User { get; private set; }
    public FakeAccessGuard Guard { get; private set; }

    /// <summary>Mardi 15/12/2026 08:00 UTC : premier créneau de 30 minutes de la plage.</summary>
    public DateTime SlotStart { get; } = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    public Guid Professional => Agenda.Professional;
    public Guid Clinic => Agenda.Clinic;
    public Guid Site => Agenda.ClinicSite;
    public Guid Act => Agenda.Act30;

    public BookingWorld()
    {
        Appointments = new FakeAppointmentRepository(Agenda.Context);
        Dispatcher = new RoutingDomainEventDispatcher(Agenda.Outbox, Loggers);
        Planner = new BookingPlanner(Agenda.Windows, Agenda.Repository, Listings, Agenda.Context, Agenda.Options, Agenda.Booking, Agenda.Clock);
        Offers = new WaitlistOfferService(Waitlist, Planner, Agenda.Outbox, Agenda.Clock);
        Guardianships.Add(Patient, Dependent);
        foreach (var patient in new[] { Patient, Dependent, Stranger })
            Eligibility.Allow(patient);

        Agenda.Repository.AllActs.RemoveAll(a => a.Id == Act);
        Agenda.Repository.AllActs.Add(AgendaAct.Create(Act, Clinic, Professional, "Consultation", 30, true, false, AgendaWorld.Now, feeXof: 5000));
        Agenda.AddRule(Clinic, Site, 2, "08:00", "12:00", [Act]);
        Publish();
        User = new TestPatientUser(Patient);
        Guard = new FakeAccessGuard(User, Guardianships, Agenda.Context);
    }

    /// <summary>Publie les fiches du praticien et de l'établissement (D8).</summary>
    public void Publish(bool professional = true, bool establishment = true)
    {
        Listings.All.RemoveAll(_ => true);
        Listings.All.Add(new ListingEntry { Kind = ListingEntry.ProfessionalKind, TargetId = Professional, DisplayName = "Dr Koffi", Published = professional, LastEventAt = AgendaWorld.Now });
        Listings.All.Add(new ListingEntry { Kind = ListingEntry.EstablishmentKind, TargetId = Clinic, DisplayName = "Clinique", Published = establishment, LastEventAt = AgendaWorld.Now });
    }

    /// <summary>Se connecte comme le patient donné.</summary>
    public void As(Guid patient)
    {
        User = new TestPatientUser(patient);
        Guard = new FakeAccessGuard(User, Guardianships, Agenda.Context);
        Agenda.Context.Use(null, patient);
    }

    /// <summary>Se connecte comme un professionnel de la clinique avec les rôles donnés.</summary>
    public void AsStaff(params string[] roles)
    {
        User = new TestUser(Professional, roles);
        Guard = new FakeAccessGuard(User, Guardianships, Agenda.Context);
        Agenda.Context.Use(Clinic);
    }

    public BookAppointmentCommand Book(Guid? patientId = null, DateTime? start = null, string paymentMode = "on_site", Guid? slotId = null, Guid? offerId = null, Guid? site = null)
    {
        var begin = start ?? SlotStart;
        var siteId = site ?? Site;
        return new BookAppointmentCommand(Professional, siteId, Act, begin, slotId ?? SlotId.Create(Professional, siteId, Act, begin), patientId, null, paymentMode, offerId);
    }

    public BookAppointmentCommandHandler BookHandler() => new(
        User, Guard, EligibilityChecks, Planner, Appointments, Agenda.Repository, Waitlist, PatientLock, Agenda.Context, Dispatcher, Agenda.UnitOfWork, Agenda.Recalculator, Agenda.Booking, Agenda.Clock,
        new Microsoft.Extensions.Logging.Logger<BookAppointmentCommandHandler>(Loggers));

    public CancelAppointmentCommandHandler CancelHandler() => new(
        User, Guard, Appointments, Agenda.Repository, SystemAccess, Offers, Agenda.Context, Dispatcher, Agenda.UnitOfWork, Agenda.Recalculator, Agenda.Clock,
        new Microsoft.Extensions.Logging.Logger<CancelAppointmentCommandHandler>(Loggers));

    public RescheduleAppointmentCommandHandler RescheduleHandler() => new(
        User, Guard, EligibilityChecks, Planner, Appointments, Agenda.Repository, SystemAccess, Offers, PatientLock, Agenda.Context, Dispatcher, Agenda.UnitOfWork, Agenda.Recalculator, Agenda.Clock,
        new Microsoft.Extensions.Logging.Logger<RescheduleAppointmentCommandHandler>(Loggers));

    /// <summary>Réserve réellement un rendez-vous du patient connecté (par le gestionnaire) et le rend.</summary>
    public async Task<AppointmentAggregate> BookedAsync(Guid? patientId = null, DateTime? start = null)
    {
        var result = await BookHandler().HandleAsync(Book(patientId, start), CancellationToken.None);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Code : string.Empty);
        return Appointments.All.Single(a => a.Id == result.Value.Id);
    }

    public IEnumerable<T> Published<T>(string routingKey) where T : Healthy.Shared.IntegrationEvents.IntegrationEvent =>
        Agenda.Outbox.Events.Where(e => e.RoutingKey == routingKey).Select(e => e.Event).OfType<T>();
}
