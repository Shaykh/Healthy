using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Déplacement (US-036, V3) : même praticien, même acte, un site du même établissement.</summary>
public class RescheduleViewModelTests
{
    private sealed class Availability : IAvailabilityApi
    {
        public List<SlotModel> Slots { get; } = [];

        public List<Guid> Acts { get; } = [];

        public Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
        {
            Acts.Add(actId);
            return Task.FromResult(ApiResult<IReadOnlyList<SlotModel>>.Success(Slots));
        }
    }

    private readonly FakeAppointmentApi _api = new();
    private readonly FakeDirectoryApi _directory = new();
    private readonly Availability _availability = new();
    private readonly IdempotencyKeys _keys = new();
    private readonly Guid _elsewhere = Guid.NewGuid();
    private readonly AppointmentModel _appointment = BookingData.Appointment();

    private static SlotModel Free(Guid site, int hour) =>
        new(Guid.NewGuid(), Act, site, new DateTimeOffset(2026, 12, 30, hour, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 30, hour, 30, 0, TimeSpan.Zero));

    public RescheduleViewModelTests()
    {
        _api.Appointment = ApiResult<AppointmentModel>.Success(_appointment);
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Success(new ProfessionalProfileModel(
            Professional, "Dr Aya", "Medecin", null, null, true, 15000, [], [],
            [new SiteModel(Site, Establishment, "Cabinet", "Niangon", null, null, null, null, null, null), new SiteModel(_elsewhere, Guid.NewGuid(), "Autre", "Riviera", null, null, null, null, null, null)], []));
        _availability.Slots.AddRange([Free(Site, 9), Free(_elsewhere, 10)]);
    }

    private RescheduleViewModel Create() =>
        new(_api, _directory, BookingData.PatientApi(), new FakeTokens(), new StoredAppointmentCache(new InMemorySecureStore()), _keys,
            new SlotPickerViewModel(_availability, new FakeDataSaving(), new FixedTimeProvider(Now)));

    private async Task<RescheduleViewModel> ChosenAsync()
    {
        var model = Create();
        await model.LoadAsync(_appointment.Id);
        model.Choose(model.Slots.Days.Single().Slots.Single());
        return model;
    }

    [Fact]
    public async Task Given_AnAppointment_When_Loading_Then_OnlySlotsOfTheSameEstablishmentForTheSameAct()
    {
        var model = Create();

        await model.LoadAsync(_appointment.Id);

        model.Slots.Days.SelectMany(d => d.Slots).ShouldHaveSingleItem().SiteId.ShouldBe(Site);
        _availability.Acts.ShouldAllBe(a => a == Act);
        model.ProfessionalName.ShouldBe("Dr Aya");
        model.CanConfirm.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AChosenSlot_When_Confirming_Then_TheSameProfessionalAndActAreSent()
    {
        var model = await ChosenAsync();
        model.CanConfirm.ShouldBeTrue();
        var slot = model.ChosenSlot!;

        await model.ConfirmAsync();

        var sent = _api.Rescheduled.ShouldHaveSingleItem().Slot;
        sent.ProfessionalId.ShouldBe(Professional);
        sent.ActId.ShouldBe(Act);
        sent.SlotId.ShouldBe(slot.Id);
        model.IsDone.ShouldBeTrue();
        model.SuccessKey.ShouldBe("appointments.rescheduled");
        model.CanConfirm.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASlotTakenMeanwhile_When_Confirming_Then_AlternativesLimitedToTheEstablishment()
    {
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Problem("appointment.slot_unavailable")), [Free(Site, 14), Free(_elsewhere, 15)]);
        var model = await ChosenAsync();

        await model.ConfirmAsync();

        model.IsDone.ShouldBeFalse();
        model.IsSlotTaken.ShouldBeTrue();
        model.CanConfirm.ShouldBeFalse();
        model.ErrorKey.ShouldBe("errors.appointment.slot_unavailable");
        var alternative = model.AlternativeDays.Single().Slots.ShouldHaveSingleItem();
        model.Choose(alternative);
        model.IsSlotTaken.ShouldBeFalse();
        model.ChosenSlot.ShouldBe(alternative);
    }

    [Fact]
    public async Task Given_ANetworkCut_When_Confirming_Then_ConnectionNeededAndTheSameKeyOnRetry()
    {
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Offline), []);
        var model = await ChosenAsync();

        await model.ConfirmAsync();
        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe("appointments.offline_reschedule");
        _api.Rescheduled[1].Key.ShouldBe(_api.Rescheduled[0].Key);
    }

    [Fact]
    public async Task Given_AnUnreadableAppointment_When_Loading_Then_TheErrorAndNoConfirmation()
    {
        _api.Appointment = ApiResult<AppointmentModel>.Failure(Offline);
        var model = Create();

        await model.LoadAsync(_appointment.Id);
        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe("appointments.offline_reschedule");
        _api.Rescheduled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnUnpublishedPractitioner_When_Loading_Then_TheError()
    {
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Failure(Problem("directory.not_found", 404));
        var model = Create();

        await model.LoadAsync(_appointment.Id);

        model.ErrorKey.ShouldBe("errors.directory.not_found");
        model.Slots.Days.ShouldBeEmpty();
    }
}
