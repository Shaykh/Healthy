using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Notifications;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Patients;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Jeux de données et ports contrôlés des écrans de la réservation.</summary>
internal static class BookingData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    public static readonly Guid Professional = Guid.NewGuid();
    public static readonly Guid Site = Guid.NewGuid();
    public static readonly Guid Establishment = Guid.NewGuid();
    public static readonly Guid Act = Guid.NewGuid();
    public static readonly Guid Me = Guid.NewGuid();
    public static readonly Guid Child = Guid.NewGuid();

    public static SlotSelectionModel Selection(int hour = 9) =>
        new(Professional, Site, Act, new DateTimeOffset(2026, 12, 30, hour, 0, 0, TimeSpan.Zero), Guid.NewGuid());

    public static AppointmentModel Appointment(string code = "RDV-1", int days = 6, string status = AppointmentStatuses.Confirmed, Guid? patient = null) => new()
    {
        Id = Guid.NewGuid(),
        Code = code,
        EstablishmentId = Establishment,
        ProfessionalId = Professional,
        SiteId = Site,
        ActId = Act,
        PatientId = patient ?? Me,
        Start = Now.AddDays(days),
        End = Now.AddDays(days).AddMinutes(30),
        Status = status,
        ActLabel = "Consultation",
        ProfessionalName = "Dr Aya",
        SiteName = "Niangon",
        CancellableFreeUntil = Now.AddDays(days - 1),
        AmountXof = 15000,
    };

    public static ApiProblem Problem(string code, int status = 409) => new() { Code = code, Status = status };

    public static ApiProblem Offline => Problem("gateway.upstream_unavailable", 502);

    public static FakePatientAccountApi PatientApi() => new()
    {
        Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { Id = Me, FirstName = "Aya", LastName = "Kouassi" }),
        Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([new PatientProfileModel { Id = Child, FirstName = "Awa", LastName = "Kouassi" }]),
    };

    /// <summary>Session déjà connectée dont le jeton porte le sujet donné.</summary>
    public static async Task<(SessionService Session, FakeAuthenticationService Authentication)> SignedInAsync(string subject = "sub-1")
    {
        var authentication = new FakeAuthenticationService { NextSignIn = new SignInResult(SignInStatus.Succeeded, new AuthTokens(Jwt(subject), "refresh-1")) };
        var session = new SessionService(authentication, new InMemoryTokenStore(), new FakeDeviceUnlock(), new FixedTimeProvider(Now));
        await session.SignInAsync();
        return (session, authentication);
    }

    public static string Jwt(string subject) =>
        "h." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($$"""{"sub":"{{subject}}"}""")).TrimEnd('=') + ".s";
}

internal sealed class FakeAppointmentApi : IAppointmentApi
{
    public ApiResult<BookingConditionsModel> Conditions { get; set; } =
        ApiResult<BookingConditionsModel>.Success(new BookingConditionsModel("Consultation", 30, 15000, 24, true));

    public Func<BookingDraft, BookingOutcome> Book { get; set; } = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(BookingData.Appointment()), []);

    public List<(BookingDraft Draft, Guid Key)> Booked { get; } = [];

    public Func<bool, ApiResult<AppointmentListing>> Mine { get; set; } = _ => ApiResult<AppointmentListing>.Success(new AppointmentListing([], 0));

    public int ListCalls { get; private set; }

    public TaskCompletionSource? ListGate { get; set; }

    public ApiResult<AppointmentModel> Appointment { get; set; } = ApiResult<AppointmentModel>.Success(BookingData.Appointment());

    public ApiResult<AppointmentModel> Cancelled { get; set; } = ApiResult<AppointmentModel>.Success(BookingData.Appointment(status: AppointmentStatuses.Cancelled));

    public List<(Guid Id, string? Reason)> Cancels { get; } = [];

    public Func<SlotSelectionModel, BookingOutcome> Reschedule { get; set; } = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(BookingData.Appointment()), []);

    public List<(Guid Id, SlotSelectionModel Slot, Guid Key)> Rescheduled { get; } = [];

    public ApiResult<WaitlistEntryModel> Joined { get; set; } =
        ApiResult<WaitlistEntryModel>.Success(new WaitlistEntryModel(Guid.NewGuid(), BookingData.Professional, null, "Dr Aya", null));

    public List<(Guid Professional, Guid? Patient, DateTimeOffset? Until, Guid Key)> Joins { get; } = [];

    public ApiResult<IReadOnlyList<WaitlistEntryModel>> Waitlist { get; set; } = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Success([]);

    public ApiResult Left { get; set; } = ApiResult.Success();

    public List<Guid> Removed { get; } = [];

    public ApiResult<WaitlistOfferModel> Offer { get; set; } = ApiResult<WaitlistOfferModel>.Success(new WaitlistOfferModel(
        Guid.NewGuid(), BookingData.Child, BookingData.Selection(), BookingData.Now.AddDays(6).AddMinutes(30), "Dr Aya", "Niangon", "Consultation", BookingData.Now.AddMinutes(30)));

    public Task<ApiResult<BookingConditionsModel>> GetConditionsAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default) => Task.FromResult(Conditions);

    public Task<BookingOutcome> BookAsync(BookingDraft draft, Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        Booked.Add((draft, idempotencyKey));
        return Task.FromResult(Book(draft));
    }

    public async Task<ApiResult<AppointmentListing>> ListMineAsync(bool upcoming, int page = 1, CancellationToken cancellationToken = default)
    {
        ListCalls++;
        if (ListGate is not null)
        {
            await ListGate.Task;
        }

        return Mine(upcoming);
    }

    public Task<ApiResult<AppointmentModel>> GetAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Appointment);

    public Task<ApiResult<AppointmentModel>> CancelAsync(Guid id, string? reason, CancellationToken cancellationToken = default)
    {
        Cancels.Add((id, reason));
        return Task.FromResult(Cancelled);
    }

    public Task<BookingOutcome> RescheduleAsync(Guid id, SlotSelectionModel slot, Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        Rescheduled.Add((id, slot, idempotencyKey));
        return Task.FromResult(Reschedule(slot));
    }

    public Task<ApiResult<WaitlistEntryModel>> JoinWaitlistAsync(Guid professionalId, Guid? patientId, DateTimeOffset? wantedTo, Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        Joins.Add((professionalId, patientId, wantedTo, idempotencyKey));
        return Task.FromResult(Joined);
    }

    public Task<ApiResult<IReadOnlyList<WaitlistEntryModel>>> ListWaitlistAsync(CancellationToken cancellationToken = default) => Task.FromResult(Waitlist);

    public Task<ApiResult> LeaveWaitlistAsync(Guid entryId, CancellationToken cancellationToken = default)
    {
        Removed.Add(entryId);
        return Task.FromResult(Left);
    }

    public Task<ApiResult<WaitlistOfferModel>> GetOfferAsync(Guid offerId, CancellationToken cancellationToken = default) => Task.FromResult(Offer);
}

internal sealed class FakeNotificationApi : INotificationApi
{
    public ApiResult<NotificationPage> Page { get; set; } = ApiResult<NotificationPage>.Success(new NotificationPage([], 0));

    public ApiResult Marked { get; set; } = ApiResult.Success();

    public List<Guid> Reads { get; } = [];

    public ApiResult<NotificationPreferencesModel> Preferences { get; set; } =
        ApiResult<NotificationPreferencesModel>.Success(new NotificationPreferencesModel(true, true));

    public ApiResult<NotificationPreferencesModel>? SaveAnswer { get; set; }

    public List<NotificationPreferencesModel> Saved { get; } = [];

    public Task<ApiResult<NotificationPage>> ListAsync(int page = 1, CancellationToken cancellationToken = default) => Task.FromResult(Page);

    public Task<ApiResult> MarkReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Reads.Add(id);
        return Task.FromResult(Marked);
    }

    public Task<ApiResult<NotificationPreferencesModel>> GetPreferencesAsync(CancellationToken cancellationToken = default) => Task.FromResult(Preferences);

    public Task<ApiResult<NotificationPreferencesModel>> SavePreferencesAsync(NotificationPreferencesModel preferences, CancellationToken cancellationToken = default)
    {
        Saved.Add(preferences);
        return Task.FromResult(SaveAnswer ?? ApiResult<NotificationPreferencesModel>.Success(preferences));
    }
}

internal sealed class FakeCalendar : ICalendarPublisher
{
    public List<(string Name, string Content)> Published { get; } = [];

    public Task PublishAsync(string fileName, string content)
    {
        Published.Add((fileName, content));
        return Task.CompletedTask;
    }

    public void Clear()
    {
    }
}
