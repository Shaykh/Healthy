using System.Reflection;
using Healthy.Shared.IntegrationEvents;
using Shouldly;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Contrat des événements de la plateforme (itérations 12 à 17, critère d'acceptation 7, CT-12-023, REV-12-003) : pour chacun, l'ensemble <b>exact</b> des
/// propriétés publiques propres à l'événement (hors enveloppe <see cref="IntegrationEvent"/>) et la classification de la fiche du § 4 du catalogue
/// (<c>docs/events/catalogue-evenements.md</c>, « Plateforme (itération 12) »). Un champ ajouté, retiré ou renommé, ou une classification modifiée, fait échouer le test :
/// la fiche du catalogue doit alors être corrigée d'abord. <c>EstablishmentId</c> appartient à l'enveloppe. La routing key de chaque événement est vérifiée
/// dans les tests d'application de son service producteur, à partir du faux <c>IOutboxWriter</c>.
/// </summary>
public sealed class PlatformEventContractTests
{
    private static readonly Assembly EventsAssembly = typeof(IntegrationEvent).Assembly;

    private static readonly string[] AuditFields = ["ActorId", "ActorRoles", "Action", "SubjectKind", "SubjectId", "Reason", "OccurredAt"];

    /// <summary>Fiches : type, classification, champs propres (ordre alphabétique).</summary>
    private static readonly (string Type, DataClassification Classification, string[] Fields)[] Contract =
    [
        ("Staff.ProfessionalRegisteredIntegrationEvent", DataClassification.Personal, ["Email", "FirstName", "LastName", "ProfessionalId"]),
        ("Staff.ProfessionalProfileChangedIntegrationEvent", DataClassification.Public, ["Bio", "DisplayName", "Gender", "Profession", "ProfessionalId", "SpecialtyCodes"]),
        ("Staff.ProfessionalSubmittedIntegrationEvent", DataClassification.Internal, ["ProfessionalId", "SubmittedAt"]),
        ("Staff.ProfessionalVerifiedIntegrationEvent", DataClassification.Internal, ["Profession", "ProfessionalId", "SpecialtyCodes", "VerifiedAt", "VerifiedBy"]),
        ("Staff.ProfessionalRejectedIntegrationEvent", DataClassification.Internal, ["ProfessionalId", "Reason", "RejectedAt"]),
        ("Staff.ProfessionalSuspendedIntegrationEvent", DataClassification.Internal, ["CancelUpcomingAppointments", "ProfessionalId", "Reason", "Until"]),
        ("Staff.ProfessionalVerificationWithdrawnIntegrationEvent", DataClassification.Internal, ["ProfessionalId"]),
        ("Staff.MembershipChangedIntegrationEvent", DataClassification.Internal, ["MembershipId", "ProfessionalId", "Roles", "Status"]),
        ("Staff.MemberInvitedIntegrationEvent", DataClassification.Personal, ["Email", "ExpiresAt", "InvitationLink", "MembershipId", "Roles"]),
        ("Staff.ActChangedIntegrationEvent", DataClassification.Internal, ["ActId", "CmuCovered", "Deleted", "DepositXof", "DurationMinutes", "FeeXof", "Label", "OnlineBooking", "ProfessionalId"]),
        ("Staff.StaffAdminActionRecordedIntegrationEvent", DataClassification.Internal, AuditFields),
        ("Directory.EstablishmentCreatedIntegrationEvent", DataClassification.Internal, ["CreatedByKeycloakUserId", "Kind"]),
        ("Directory.EstablishmentSubmittedIntegrationEvent", DataClassification.Internal, ["SubmittedAt"]),
        ("Directory.EstablishmentVerifiedIntegrationEvent", DataClassification.Internal, ["Name", "VerifiedAt"]),
        ("Directory.EstablishmentRejectedIntegrationEvent", DataClassification.Internal, ["Name", "Reason", "RejectedAt"]),
        ("Directory.EstablishmentSuspendedIntegrationEvent", DataClassification.Internal, ["CancelUpcomingAppointments", "Name", "Reason", "Until"]),
        ("Directory.EstablishmentSettingsChangedIntegrationEvent", DataClassification.Internal, ["EffectiveFrom", "Settings", "Version"]),
        ("Directory.ReferentialChangedIntegrationEvent", DataClassification.Public, ["Active", "Code", "Kind", "Label", "ParentCode", "RequiresOrderRegistration"]),
        ("Directory.DirectoryAdminActionRecordedIntegrationEvent", DataClassification.Internal, AuditFields),
        ("Compliance.VerificationDocumentAddedIntegrationEvent", DataClassification.Internal, ["DocumentId", "Kind", "SubjectId", "SubjectKind"]),
        ("Patient.PatientRegisteredIntegrationEvent", DataClassification.Personal, ["Channel", "KeycloakUserId", "MissingFields", "PatientId", "Phone", "RegisteredAt"]),
        ("Patient.PatientProfileUpdatedIntegrationEvent", DataClassification.Personal, ["ChangedFields", "MissingFields", "PatientId", "UpdatedAt"]),
        ("Patient.DependentAddedIntegrationEvent", DataClassification.Personal, ["DependentPatientId", "GuardianKind", "GuardianPatientId", "LegalRepresentative", "MissingFields", "Relationship"]),
        ("Patient.DependentGuardianAddedIntegrationEvent", DataClassification.Personal, ["AddedByPatientId", "DependentPatientId", "GuardianKind", "GuardianPatientId"]),
        ("Patient.DependentUpdatedIntegrationEvent", DataClassification.Personal, ["ChangedFields", "DependentPatientId", "GuardianKind", "GuardianPatientId", "MissingFields", "Relationship"]),
        ("Patient.DependentRemovedIntegrationEvent", DataClassification.Personal, ["DependentPatientId", "GuardianPatientId", "RemovedAt"]),
        ("Patient.PatientPhoneChangedIntegrationEvent", DataClassification.Personal, ["ChangedAt", "NewPhone", "OldPhone", "PatientId"]),
        ("Patient.PatientDeletionRequestedIntegrationEvent", DataClassification.Personal, ["EffectiveAt", "PatientId", "RequestedAt"]),
        ("Patient.PatientDeletionCancelledIntegrationEvent", DataClassification.Personal, ["CancelledAt", "PatientId"]),
        ("Patient.PatientAccountDeletedIntegrationEvent", DataClassification.Personal, ["AnonymisedDependentIds", "PatientId"]),
        ("Patient.PatientAdminActionRecordedIntegrationEvent", DataClassification.Internal, AuditFields),
        ("Compliance.ConsentGrantedIntegrationEvent", DataClassification.Personal, ["ConsentId", "GrantedByPatientId", "Kind", "PatientId", "Version"]),
        ("Compliance.ConsentRevokedIntegrationEvent", DataClassification.Personal, ["ConsentId", "GrantedByPatientId", "Kind", "PatientId", "Version"]),
        ("Directory.DirectoryListingChangedIntegrationEvent", DataClassification.Public, ["DisplayName", "Kind", "Published", "TargetId"]),
        ("Compliance.CoverageCatalogImportedIntegrationEvent", DataClassification.Public, ["ConventionedEstablishmentIds", "ImportedAt", "ReferenceDate", "VersionId"]),
        ("Appointment.SlotsChangedIntegrationEvent", DataClassification.Public, ["NextAvailableAt", "ProfessionalId", "SiteId"]),
        ("Appointment.AppointmentBookedIntegrationEvent", DataClassification.Personal, ["ActId", "AmountXof", "AppointmentId", "BookedByPatientId", "Code", "PatientId", "PaymentMode", "ProfessionalId", "SiteId", "Start"]),
        ("Appointment.AppointmentCancelledV2IntegrationEvent", DataClassification.Personal, ["AppointmentId", "BookedByPatientId", "CancelledBy", "Code", "PatientId", "ProfessionalId", "RefundEligible", "SiteId", "Start", "WasConfirmed"]),
        ("Appointment.AppointmentRescheduledV2IntegrationEvent", DataClassification.Personal, ["AppointmentId", "BookedByPatientId", "Code", "NewStart", "OldStart", "PatientId", "ProfessionalId", "SiteId"]),
        ("Appointment.SlotReleasedIntegrationEvent", DataClassification.Personal, ["ActId", "ExpiresAt", "OfferId", "ProfessionalId", "RecipientPatientId", "SiteId", "SlotId", "Start", "WaitlistPatientId"]),
        ("Directory.SiteChangedIntegrationEvent", DataClassification.Internal, ["Active", "Name", "SiteId"]),
        ("Notification.NotificationDeliveryFailedIntegrationEvent", DataClassification.Internal, ["Channel", "NotificationId", "ReasonCode"]),
        ("Appointment.AppointmentPaymentRequestedIntegrationEvent", DataClassification.Personal, ["AmountXof", "AppointmentId", "BookedByPatientId", "Code", "ExpiresAt", "PatientId"]),
        ("Appointment.AppointmentPaymentUnappliedIntegrationEvent", DataClassification.Internal, ["AppointmentId", "PaymentId", "ReasonCode"]),
        ("Appointment.AppointmentExpiredIntegrationEvent", DataClassification.Personal, ["AppointmentId", "BookedByPatientId", "Code", "PatientId"]),
        ("Payment.PaymentSucceededIntegrationEvent", DataClassification.Personal, ["AmountXof", "AppointmentId", "BookedByPatientId", "Channel", "PatientId", "PaymentId", "ProviderReference", "SucceededAt"]),
        ("Payment.PaymentFailedIntegrationEvent", DataClassification.Personal, ["AppointmentId", "BookedByPatientId", "Code", "PatientId", "PaymentId", "ReasonCode"]),
        ("Payment.PaymentRefundedIntegrationEvent", DataClassification.Personal, ["AmountXof", "AppointmentId", "BookedByPatientId", "Cause", "Code", "PatientId", "PaymentId", "RefundId"]),
        ("Payment.PaymentAdminActionRecordedIntegrationEvent", DataClassification.Internal, AuditFields),
        ("Appointment.AppointmentAdminActionRecordedIntegrationEvent", DataClassification.Internal, AuditFields),
    ];

    public static TheoryData<string> EventTypes()
    {
        var data = new TheoryData<string>();
        foreach (var (type, _, _) in Contract)
            data.Add(type);
        return data;
    }

    private static Type Resolve(string type) =>
        EventsAssembly.GetType($"Healthy.Shared.IntegrationEvents.{type}", throwOnError: true)!;

    private static string[] OwnProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Given_PlatformEvents_When_Counting_Then_ThereAreFiftyAndTheyAreExactlyTheOnesOfTheNamespaces()
    {
        Contract.Length.ShouldBe(50);
        var platform = EventsAssembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t))
            .Where(t => t.Namespace is "Healthy.Shared.IntegrationEvents.Directory" or "Healthy.Shared.IntegrationEvents.Compliance"
                        || (t.Namespace == "Healthy.Shared.IntegrationEvents.Patient" && t.Name is not ("PatientCreatedIntegrationEvent" or "PatientUpdatedIntegrationEvent"))
                        || t.Namespace is "Healthy.Shared.IntegrationEvents.Appointment" or "Healthy.Shared.IntegrationEvents.Notification" or "Healthy.Shared.IntegrationEvents.Payment"
                        || (t.Namespace == "Healthy.Shared.IntegrationEvents.Staff" && t.Name is not ("StaffCreatedIntegrationEvent" or "StaffUpdatedIntegrationEvent")))
            .Select(t => $"{t.Namespace!["Healthy.Shared.IntegrationEvents.".Length..]}.{t.Name}")
            .Order(StringComparer.Ordinal);

        platform.ShouldBe(Contract.Select(c => c.Type).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(EventTypes))]
    public void Given_PlatformEvent_When_ReadingPublicProperties_Then_TheyAreExactlyTheFieldsOfTheCatalogueCard(string type)
    {
        var expected = Contract.Single(c => c.Type == type).Fields.Order(StringComparer.Ordinal).ToArray();

        OwnProperties(Resolve(type)).ShouldBe(expected, type);
    }

    [Theory]
    [MemberData(nameof(EventTypes))]
    public void Given_PlatformEvent_When_ReadingClassification_Then_ItIsTheOneOfTheCatalogueCard(string type)
    {
        var attribute = (EventClassificationAttribute?)Attribute.GetCustomAttribute(Resolve(type), typeof(EventClassificationAttribute));

        attribute.ShouldNotBeNull(type);
        attribute.Classification.ShouldBe(Contract.Single(c => c.Type == type).Classification, type);
    }

    [Theory]
    [InlineData("Appointment.AppointmentBookedIntegrationEvent")]
    [InlineData("Appointment.AppointmentCancelledV2IntegrationEvent")]
    [InlineData("Appointment.AppointmentRescheduledV2IntegrationEvent")]
    [InlineData("Appointment.SlotReleasedIntegrationEvent")]
    public void Given_AppointmentEvent_When_ReadingPublicProperties_Then_NoReasonPhoneNameSpecialtyOrFreeText(string type)
    {
        // Catalogue § 4 et § 6.3 : ni motif d'annulation (texte libre, V11), ni téléphone, nom, spécialité ou libellé dans un événement de rendez-vous.
        var forbidden = new[] { "Reason", "CancellationReason", "Phone", "Name", "DisplayName", "Label", "ActLabel", "Specialty", "Notes", "Email" };

        OwnProperties(Resolve(type)).ShouldNotContain(property => forbidden.Contains(property), type);
    }

    [Fact] // Itération 17 : champs additifs de `appointment.cancelled.v2`, absents = vrai.
    public void Given_CancellationPublishedBeforeIteration17_When_Deserialising_Then_RefundEligibleAndWasConfirmedAreTrue()
    {
        var message = System.Text.Json.JsonSerializer.Deserialize<Healthy.Shared.IntegrationEvents.Appointment.AppointmentCancelledV2IntegrationEvent>(
            """{"appointmentId":"00000000-0000-0000-0000-000000000001"}""", IntegrationEventJson.Options)!;

        message.RefundEligible.ShouldBeTrue();
        message.WasConfirmed.ShouldBeTrue();
    }

    [Fact] // REV-16-009 : champ additif ; un message publié avant son ajout reste lisible.
    public void Given_AccountDeletedMessageWithoutDependents_When_Deserialising_Then_TheListIsEmpty()
    {
        var message = System.Text.Json.JsonSerializer.Deserialize<Healthy.Shared.IntegrationEvents.Patient.PatientAccountDeletedIntegrationEvent>(
            """{"patientId":"00000000-0000-0000-0000-000000000001"}""", IntegrationEventJson.Options)!;

        message.AnonymisedDependentIds.ShouldBeEmpty();
    }

    [Fact]
    public void Given_SettingsChangedEvent_When_ReadingThePayload_Then_ItCarriesTheEffectiveSettingsOfTheCatalogueCard()
    {
        OwnProperties(typeof(Healthy.Shared.IntegrationEvents.Directory.EstablishmentSettingsPayload)).ShouldBe(
            ["BookingHorizonDays", "DepositPercent", "FreeCancellationHours", "MinimumNoticeHours", "OnSitePaymentAllowed", "Reminders"]);
    }
}
