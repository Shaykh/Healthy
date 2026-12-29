using Healthy.Appointment.Application.Queries.SupportListPatientAppointments;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents.Appointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>Rendez-vous d'un compte vus par l'assistance (<c>supportListPatientAppointments</c>, POL-193, D16, CT-17-019).</summary>
public sealed class SupportListPatientAppointmentsTests
{
    private readonly FakeOutboxWriter _outbox = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeBookingEligibilityRepository _eligibility = new();
    private readonly Reader _reader = new();
    private readonly Guid _patient = Guid.NewGuid();

    private sealed class Reader : ISupportAppointmentsReader
    {
        public List<SupportAppointment> Items { get; } = [];
        public (Guid Patient, int Page, int PageSize)? Asked { get; private set; }

        public Task<(IReadOnlyList<SupportAppointment> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            Asked = (patientId, page, pageSize);
            return Task.FromResult<(IReadOnlyList<SupportAppointment>, int)>((Items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), Items.Count));
        }
    }

    private sealed class SupportAgent : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string? Subject => "kc-support";
        public string? Email => null;
        public Guid? PatientId => null;
        public Guid? ProfessionalId => null;
        public IReadOnlySet<string> RealmRoles { get; } = new HashSet<string>();
        public IReadOnlySet<string> PlatformRoles { get; } = new HashSet<string> { "support" };
        public IReadOnlySet<string> ActiveEstablishmentRoles { get; } = new HashSet<string>();
    }

    private SupportListPatientAppointmentsQueryHandler Handler() => new(_reader, _eligibility, new SupportAgent(), _outbox, _unitOfWork, new FixedTimeProvider(AgendaWorld.Now));

    private static SupportAppointment Appointment(string code) => new(code, AgendaWorld.Now, "Dr Koffi", "Cabinet", "confirmed");

    private Task<Healthy.Shared.Domain.Common.Result<Healthy.Appointment.Application.DTOs.PagedSupportAppointmentsResponse>> ListAsync(int page = 1, int pageSize = 20) =>
        Handler().HandleAsync(new SupportListPatientAppointmentsQuery(_patient, page, pageSize), CancellationToken.None);

    private AppointmentAdminActionRecordedIntegrationEvent Audit() =>
        _outbox.Events.Where(e => e.RoutingKey == "appointment.admin-action-recorded").Select(e => e.Event).Cast<AppointmentAdminActionRecordedIntegrationEvent>().Single();

    [Fact]
    public async Task Given_APatientWithAppointments_When_Listing_Then_ThePageIsReturnedAndTheConsultationRecorded()
    {
        _reader.Items.AddRange([Appointment("RV-1"), Appointment("RV-2"), Appointment("RV-3")]);

        var result = await ListAsync(2, 2);

        result.Value.Items.ShouldHaveSingleItem().Code.ShouldBe("RV-3");
        (result.Value.Page, result.Value.PageSize, result.Value.TotalCount).ShouldBe((2, 2, 3));
        var audit = Audit();
        audit.Action.ShouldBe("support-view-appointments");
        audit.SubjectKind.ShouldBe("patient");
        audit.SubjectId.ShouldBe(_patient.ToString());
        audit.ActorId.ShouldBe("kc-support");
        audit.ActorRoles.ShouldBe(["support"]);
        audit.Reason.ShouldBeNull();
        _unitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AKnownAccountWithoutAppointment_When_Listing_Then_AnEmptyPage()
    {
        _eligibility.Allow(_patient);

        var result = await ListAsync();

        result.Value.Items.ShouldBeEmpty();
        Audit().SubjectId.ShouldBe(_patient.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // compte supprimé sans rendez-vous : indistinct d'un compte inconnu
    public async Task Given_NeitherAccountNorAppointment_When_Listing_Then_PatientNotFoundWithoutAudit(bool erased)
    {
        if (erased)
            _eligibility.Profiles.Add(new BookingProfile { PatientId = _patient, Erased = true });

        var result = await ListAsync();

        result.Error.Code.ShouldBe("appointment.patient_not_found");
        _outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_APageBeyondTheLast_When_Listing_Then_AnEmptyPageNotA404()
    {
        _reader.Items.Add(Appointment("RV-1"));

        var result = await ListAsync(5, 20);

        result.Value.Items.ShouldBeEmpty();
        result.Value.TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 100, true)]
    public void Given_Paging_When_Validating_Then_TheBoundsAreEnforced(int page, int pageSize, bool valid)
    {
        new SupportListPatientAppointmentsQueryValidator().Validate(new SupportListPatientAppointmentsQuery(_patient, page, pageSize)).IsValid.ShouldBe(valid);
    }
}
