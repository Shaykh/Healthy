using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>Projections des contrôles de réservation : insensibles à l'ordre et au rejeu, champ absent = inconnu, pierre tombale à la suppression.</summary>
public sealed class BookingEligibilityConsumersTests
{
    private readonly FakeBookingEligibilityRepository _repository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _patient = Guid.NewGuid();

    private BookingConsentProjection Consents() => new(_repository, _unitOfWork);

    private BookingProfileProjection Profiles() => new(_repository, _unitOfWork);

    private ConsentGrantedIntegrationEvent Granted(Guid consentId, string kind = "data_processing") =>
        new() { ConsentId = consentId, PatientId = _patient, Kind = kind, Version = "2026-12", GrantedByPatientId = _patient, OccurredOn = AgendaWorld.Now };

    private ConsentRevokedIntegrationEvent Revoked(Guid consentId, string kind = "data_processing") =>
        new() { ConsentId = consentId, PatientId = _patient, Kind = kind, Version = "2026-12", GrantedByPatientId = _patient, OccurredOn = AgendaWorld.Now };

    private Task<bool> ActiveAsync() => _repository.HasActiveConsentAsync(_patient);

    [Fact]
    public async Task Given_GrantedConsent_When_ReplayedTwice_Then_Active()
    {
        var id = Guid.NewGuid();
        await new BookingConsentGrantedIntegrationEventHandler(Consents()).HandleAsync(Granted(id));
        await new BookingConsentGrantedIntegrationEventHandler(Consents()).HandleAsync(Granted(id));

        (await ActiveAsync()).ShouldBeTrue();
        _repository.Consents.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_RevocationAndGrantInAnyOrder_When_Applied_Then_Inactive(bool revocationFirst)
    {
        var id = Guid.NewGuid();
        var granted = new BookingConsentGrantedIntegrationEventHandler(Consents());
        var revoked = new BookingConsentRevokedIntegrationEventHandler(Consents());
        if (revocationFirst)
        {
            await revoked.HandleAsync(Revoked(id));
            await granted.HandleAsync(Granted(id));
        }
        else
        {
            await granted.HandleAsync(Granted(id));
            await revoked.HandleAsync(Revoked(id));
        }

        (await ActiveAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NewVersion_When_ReplacedConsentArrivesAfterTheNewOne_Then_Active()
    {
        var (old, current) = (Guid.NewGuid(), Guid.NewGuid());
        await new BookingConsentGrantedIntegrationEventHandler(Consents()).HandleAsync(Granted(current));
        await new BookingConsentRevokedIntegrationEventHandler(Consents()).HandleAsync(Revoked(old));

        (await ActiveAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OtherKind_When_Consumed_Then_Ignored()
    {
        await new BookingConsentGrantedIntegrationEventHandler(Consents()).HandleAsync(Granted(Guid.NewGuid(), "terms_of_use"));
        await new BookingConsentRevokedIntegrationEventHandler(Consents()).HandleAsync(Revoked(Guid.NewGuid(), "marketing"));

        _repository.Consents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RegisteredThenUpdated_When_OlderEventArrivesLate_Then_Ignored()
    {
        await new BookingPatientRegisteredIntegrationEventHandler(Profiles()).HandleAsync(
            new PatientRegisteredIntegrationEvent { PatientId = _patient, MissingFields = ["gender"], OccurredOn = AgendaWorld.Now });
        await new BookingPatientProfileUpdatedIntegrationEventHandler(Profiles()).HandleAsync(
            new PatientProfileUpdatedIntegrationEvent { PatientId = _patient, MissingFields = [], OccurredOn = AgendaWorld.Now.AddMinutes(5) });
        await new BookingPatientRegisteredIntegrationEventHandler(Profiles()).HandleAsync(
            new PatientRegisteredIntegrationEvent { PatientId = _patient, MissingFields = ["gender"], OccurredOn = AgendaWorld.Now });

        _repository.Profile(_patient).MissingFields.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_MessageWithoutMissingFields_When_Consumed_Then_KnownStateKeptAndUnknownStaysUnknown()
    {
        var handler = new BookingPatientProfileUpdatedIntegrationEventHandler(Profiles());
        await handler.HandleAsync(new PatientProfileUpdatedIntegrationEvent { PatientId = _patient, OccurredOn = AgendaWorld.Now });
        _repository.Profiles.ShouldBeEmpty();

        await handler.HandleAsync(new PatientProfileUpdatedIntegrationEvent { PatientId = _patient, MissingFields = [], OccurredOn = AgendaWorld.Now });
        await handler.HandleAsync(new PatientProfileUpdatedIntegrationEvent { PatientId = _patient, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        _repository.Profile(_patient).MissingFields.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ErasedPatient_When_LateMessagesArrive_Then_NothingComesBack()
    {
        await Profiles().EraseAsync(_patient, AgendaWorld.Now);

        await new BookingConsentGrantedIntegrationEventHandler(Consents()).HandleAsync(Granted(Guid.NewGuid()));
        await new BookingPatientProfileUpdatedIntegrationEventHandler(Profiles()).HandleAsync(
            new PatientProfileUpdatedIntegrationEvent { PatientId = _patient, MissingFields = [], OccurredOn = AgendaWorld.Now.AddDays(1) });

        (await ActiveAsync()).ShouldBeFalse();
        _repository.Profile(_patient).MissingFields.ShouldBeNull();
        _repository.Profile(_patient).Erased.ShouldBeTrue();
    }
}
