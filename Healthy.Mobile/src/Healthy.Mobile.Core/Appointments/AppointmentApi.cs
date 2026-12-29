using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Api.V1.Appointments.Mine;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Appointments;

/// <summary>Appels de la réservation et de la liste d'attente (itération 16) ; les erreurs sont rendues en <see cref="ApiResult"/>.</summary>
public interface IAppointmentApi
{
    /// <summary><c>getBookingConditions</c> (anonyme).</summary>
    Task<ApiResult<BookingConditionsModel>> GetConditionsAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default);

    /// <summary><c>bookAppointment</c>, avec le mode de paiement de la demande et la clé d'idempotence de l'intention.</summary>
    Task<BookingOutcome> BookAsync(BookingDraft draft, Guid idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary><c>listMyAppointments</c> ; <paramref name="upcoming"/> : à venir, sinon passés.</summary>
    Task<ApiResult<AppointmentListing>> ListMineAsync(bool upcoming, int page = 1, CancellationToken cancellationToken = default);

    /// <summary><c>getAppointment</c>.</summary>
    Task<ApiResult<AppointmentModel>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><c>cancelAppointment</c> ; le motif libre facultatif n'est ni mémorisé ni journalisé.</summary>
    Task<ApiResult<AppointmentModel>> CancelAsync(Guid id, string? reason, CancellationToken cancellationToken = default);

    /// <summary><c>rescheduleAppointment</c>.</summary>
    Task<BookingOutcome> RescheduleAsync(Guid id, SlotSelectionModel slot, Guid idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary><c>joinWaitlist</c>.</summary>
    Task<ApiResult<WaitlistEntryModel>> JoinWaitlistAsync(Guid professionalId, Guid? patientId, DateTimeOffset? wantedTo, Guid idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary><c>listMyWaitlistEntries</c>.</summary>
    Task<ApiResult<IReadOnlyList<WaitlistEntryModel>>> ListWaitlistAsync(CancellationToken cancellationToken = default);

    /// <summary><c>leaveWaitlist</c>.</summary>
    Task<ApiResult> LeaveWaitlistAsync(Guid entryId, CancellationToken cancellationToken = default);

    /// <summary><c>getWaitlistOffer</c>.</summary>
    Task<ApiResult<WaitlistOfferModel>> GetOfferAsync(Guid offerId, CancellationToken cancellationToken = default);
}

/// <summary>Adaptateur de <see cref="IAppointmentApi"/> sur le client d'API généré (Kiota).</summary>
public sealed class AppointmentApi : IAppointmentApi
{
    /// <summary>Nombre de rendez-vous demandés par page (maximum accepté par le serveur).</summary>
    public const int PageSize = 100;

    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public AppointmentApi(HealthyApiClient client) => _client = client;

    /// <inheritdoc />
    public Task<ApiResult<BookingConditionsModel>> GetConditionsAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () =>
        {
            var conditions = await _client.Api.V1.BookingConditions.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.ProfessionalId = professionalId;
                    configuration.QueryParameters.SiteId = siteId;
                    configuration.QueryParameters.ActId = actId;
                },
                cancellationToken) ?? new BookingConditions();
            return new BookingConditionsModel(
                conditions.ActLabel ?? string.Empty,
                conditions.DurationMinutes ?? 0,
                conditions.FeeXof ?? 0,
                conditions.FreeCancellationHours ?? 0,
                conditions.PaymentModes?.Contains(BookingConditions_paymentModes.On_site) ?? false,
                conditions.PaymentModes?.Contains(BookingConditions_paymentModes.Online) ?? false,
                conditions.OnlineAmountXof,
                KindName(conditions.OnlineAmountKind),
                conditions.LateCancellationRefund == BookingConditions_lateCancellationRefund.Retained);
        });

    /// <inheritdoc />
    public Task<BookingOutcome> BookAsync(BookingDraft draft, Guid idempotencyKey, CancellationToken cancellationToken = default) =>
        BookingAsync(async () => await _client.Api.V1.Appointments.PostAsync(
            new BookingInput
            {
                ProfessionalId = draft.Slot.ProfessionalId,
                SiteId = draft.Slot.SiteId,
                ActId = draft.Slot.ActId,
                Start = draft.Slot.Start,
                SlotId = draft.Slot.SlotId,
                PatientId = draft.PatientId,
                WaitlistOfferId = draft.WaitlistOfferId,
                PaymentMode = draft.PaymentMode == PaymentModes.Online ? BookingInput_paymentMode.Online : BookingInput_paymentMode.On_site,
            },
            ApiCalls.WithKey(idempotencyKey),
            cancellationToken));

    /// <inheritdoc />
    public Task<ApiResult<AppointmentListing>> ListMineAsync(bool upcoming, int page = 1, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () =>
        {
            var result = await _client.Api.V1.Appointments.Mine.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.Scope = upcoming ? GetScopeQueryParameterType.Upcoming : GetScopeQueryParameterType.Past;
                    configuration.QueryParameters.Page = page;
                    configuration.QueryParameters.PageSize = PageSize;
                },
                cancellationToken);
            var items = (result?.Items ?? []).Select(ToModel).ToList();
            return new AppointmentListing(items, result?.TotalCount ?? items.Count);
        });

    /// <inheritdoc />
    public Task<ApiResult<AppointmentModel>> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.Appointments[id].GetAsync(cancellationToken: cancellationToken) ?? new Appointment()));

    /// <inheritdoc />
    public Task<ApiResult<AppointmentModel>> CancelAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.Appointments[id].Cancel.PostAsync(
            new CancellationInput { Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim() },
            cancellationToken: cancellationToken) ?? new Appointment()));

    /// <inheritdoc />
    public Task<BookingOutcome> RescheduleAsync(Guid id, SlotSelectionModel slot, Guid idempotencyKey, CancellationToken cancellationToken = default) =>
        BookingAsync(async () => await _client.Api.V1.Appointments[id].Reschedule.PostAsync(
            new RescheduleInput
            {
                NewSlot = new SlotSelection { ProfessionalId = slot.ProfessionalId, SiteId = slot.SiteId, ActId = slot.ActId, Start = slot.Start, SlotId = slot.SlotId },
            },
            ApiCalls.WithKey(idempotencyKey),
            cancellationToken));

    /// <inheritdoc />
    public Task<ApiResult<WaitlistEntryModel>> JoinWaitlistAsync(Guid professionalId, Guid? patientId, DateTimeOffset? wantedTo, Guid idempotencyKey, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () => ToModel(await _client.Api.V1.Waitlist.PostAsync(
            new WaitlistInput { ProfessionalId = professionalId, PatientId = patientId, WantedTo = wantedTo },
            ApiCalls.WithKey(idempotencyKey),
            cancellationToken) ?? new WaitlistEntry()));

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<WaitlistEntryModel>>> ListWaitlistAsync(CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync<IReadOnlyList<WaitlistEntryModel>>(async () =>
            (await _client.Api.V1.Waitlist.Mine.GetAsync(cancellationToken: cancellationToken) ?? []).Select(ToModel).ToList());

    /// <inheritdoc />
    public async Task<ApiResult> LeaveWaitlistAsync(Guid entryId, CancellationToken cancellationToken = default)
    {
        var result = await ApiCalls.RunAsync(async () =>
        {
            await _client.Api.V1.Waitlist[entryId].DeleteAsync(cancellationToken: cancellationToken);
            return true;
        });
        return result.IsSuccess ? ApiResult.Success() : ApiResult.Failure(result.Problem!);
    }

    /// <inheritdoc />
    public Task<ApiResult<WaitlistOfferModel>> GetOfferAsync(Guid offerId, CancellationToken cancellationToken = default) =>
        ApiCalls.RunAsync(async () =>
        {
            var offer = await _client.Api.V1.Waitlist.Offers[offerId].GetAsync(cancellationToken: cancellationToken) ?? new WaitlistOffer();
            var slot = offer.Slot ?? new SlotSelection();
            return new WaitlistOfferModel(
                offer.Id ?? offerId,
                offer.PatientId,
                new SlotSelectionModel(slot.ProfessionalId ?? Guid.Empty, slot.SiteId ?? Guid.Empty, slot.ActId ?? Guid.Empty, slot.Start ?? default, slot.SlotId ?? Guid.Empty),
                offer.End ?? default,
                offer.ProfessionalDisplayName ?? string.Empty,
                offer.SiteName ?? string.Empty,
                offer.ActLabel ?? string.Empty,
                offer.ExpiresAt ?? default);
        });

    private static async Task<BookingOutcome> BookingAsync(Func<Task<Appointment?>> call)
    {
        IReadOnlyList<SlotModel> alternatives = [];
        var result = await ApiCalls.RunAsync(
            async () => ToModel(await call() ?? new Appointment()),
            problem => alternatives = (problem.Alternatives ?? [])
                .Where(s => s.Id is not null && s.Start is not null && s.End is not null)
                .Select(s => new SlotModel(s.Id!.Value, s.ActId ?? Guid.Empty, s.SiteId ?? Guid.Empty, s.Start!.Value, s.End!.Value))
                .ToList());
        return new BookingOutcome(result, alternatives);
    }

    private static WaitlistEntryModel ToModel(WaitlistEntry entry) =>
        new(entry.Id ?? Guid.Empty, entry.ProfessionalId ?? Guid.Empty, entry.PatientId, entry.ProfessionalDisplayName ?? string.Empty, entry.WantedTo);

    private static AppointmentModel ToModel(Appointment appointment) => new()
    {
        Id = appointment.Id ?? Guid.Empty,
        Code = appointment.Code ?? string.Empty,
        EstablishmentId = appointment.EstablishmentId,
        ProfessionalId = appointment.ProfessionalId,
        SiteId = appointment.SiteId,
        ActId = appointment.ActId,
        PatientId = appointment.PatientId,
        Start = appointment.Start ?? default,
        End = appointment.End ?? default,
        Status = StatusName(appointment.Status),
        ActLabel = appointment.ActLabel,
        ProfessionalName = appointment.ProfessionalDisplayName ?? string.Empty,
        SiteName = appointment.SiteName ?? string.Empty,
        CancellableFreeUntil = appointment.CancellableFreeUntil,
        AmountXof = appointment.AmountXof,
        PaymentMode = appointment.PaymentMode,
        OnlineAmountXof = appointment.OnlineAmountXof,
        OnlineAmountKind = KindName(appointment.OnlineAmountKind),
        HoldRemainingSeconds = appointment.HoldRemainingSeconds,
        CancellationReason = appointment.CancellationReason,
    };

    private static string? KindName(OnlineAmountKind? kind) => kind switch
    {
        OnlineAmountKind.Deposit => OnlineAmountKinds.Deposit,
        OnlineAmountKind.Full_fee => OnlineAmountKinds.FullFee,
        _ => null,
    };

    /// <summary>Valeur du contrat d'un statut généré (<c>No_show</c> donne <c>no_show</c>).</summary>
    internal static string StatusName(Appointment_status? status) => status?.ToString().ToLowerInvariant() ?? string.Empty;
}
