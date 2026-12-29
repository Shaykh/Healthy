using Healthy.Shared.ArchitectureTests.Faulty.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.Testing.Architecture;
using Shouldly;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Règle 9.M.1 (D6) : tout type d'événement d'intégration porte <c>[EventClassification]</c>. Prouve qu'un type sans attribut est détecté
/// et que les événements réels de Healthy.Shared sont tous classifiés.
/// </summary>
public sealed class EventClassificationRulesTests
{
    private static readonly System.Reflection.Assembly TestAssembly = typeof(UnclassifiedFaultyEvent).Assembly;

    [Fact]
    public void Given_EventWithoutClassificationAttribute_When_CheckingRule_Then_ItIsReported()
    {
        var result = MessagingRules.IntegrationEventsAreClassified([TestAssembly]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldHaveSingleItem().ShouldContain(nameof(UnclassifiedFaultyEvent));
    }

    [Fact]
    public void Given_AssemblyWithoutEventType_When_CheckingRuleWithRequirement_Then_RuleFailsAsVacuous()
    {
        var result = MessagingRules.IntegrationEventsAreClassified([typeof(Healthy.Shared.Domain.Common.Result).Assembly], requireAtLeastOneEvent: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_AssemblyWithoutEventType_When_CheckingRuleWithoutRequirement_Then_RuleSucceeds()
    {
        MessagingRules.IntegrationEventsAreClassified([typeof(Healthy.Shared.Domain.Common.Result).Assembly]).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_SharedIntegrationEvents_When_CheckingRule_Then_AllEventsAreClassified()
    {
        var assembly = typeof(IntegrationEvent).Assembly;

        MessagingRules.IntegrationEventsAreClassified([assembly], requireAtLeastOneEvent: true).ThrowIfFailed();

        // 16 événements historiques + 13 de l'itération 12 (Directory : 8, Compliance : 1, Staff : 4 consommés par Directory et Compliance ; 5 de Staff publiés à la Task 7 : 35 au total avec staff.professional-verification-withdrawn, décision du point d'arrêt 3) + 13 de l'itération 13 (Patient : 11, Compliance : 2) + 1 de l'itération 14 (Staff : `staff.professional-profile-changed`) + 3 (Directory : `directory.listing-changed`, Compliance : `compliance.coverage-catalog-imported`, Appointment : `appointment.slots-changed`) + 1 de l'itération 15 (Directory : `directory.site-changed`) - 6 de l'ancien modèle de rendez-vous retirés (itération 16, D1) + 4 de la plateforme (itération 16 : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`) + 1 de l'itération 16 (Notification : `notification.delivery-failed`) = 52, + 7 de l'itération 17 (Appointment : `appointment.payment-requested`, `appointment.payment-unapplied`, `appointment.expired` ; Payment : `payment.succeeded`, `payment.failed`, `payment.refunded`, `payment.admin-action-recorded`) = 59, + 1 (Appointment : `appointment.admin-action-recorded`, Task 7) = 60.
        assembly.GetTypes().Count(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t)).ShouldBe(60);
    }

    [Theory]
    [InlineData("Healthy.Shared.IntegrationEvents.Patient", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.Appointment", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.Billing", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.MedicalRecords", DataClassification.Health)]
    [InlineData("Healthy.Shared.IntegrationEvents.Inventory", DataClassification.Internal)]
    [InlineData("Healthy.Shared.IntegrationEvents.Payment", DataClassification.Personal)]
    public void Given_EventNamespace_When_ReadingAttribute_Then_ClassificationMatchesDecisionD6(string ns, DataClassification expected)
    {
        var events = typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t) && t.Namespace == ns)
            // Exception de l'itération 13 : l'événement d'audit de Patient est internal (aucune donnée de patient), comme ceux de Staff et de Directory.
            .Where(t => t.Name != "PatientAdminActionRecordedIntegrationEvent")
            // Exception de l'itération 14 : `appointment.slots-changed` ne porte que des identifiants et une date (public).
            .Where(t => t.Name != "SlotsChangedIntegrationEvent")
            // Exception de l'itération 17 : `appointment.payment-unapplied` ne porte que des identifiants et un code fermé (internal).
            .Where(t => t.Name != "AppointmentPaymentUnappliedIntegrationEvent")
            // Exception de l'itération 17 : l'événement d'audit de Payment est internal.
            .Where(t => t.Name != "PaymentAdminActionRecordedIntegrationEvent")
            // Exception de l'itération 17 : l'événement d'audit d'Appointment est internal.
            .Where(t => t.Name != "AppointmentAdminActionRecordedIntegrationEvent")
            .ToList();

        events.ShouldNotBeEmpty();
        events.ShouldAllBe(t => ((EventClassificationAttribute)Attribute.GetCustomAttribute(t, typeof(EventClassificationAttribute))!).Classification == expected);
    }

    [Fact]
    public void Given_PatientAuditEvent_When_ReadingAttribute_Then_ItIsInternal() =>
        ((EventClassificationAttribute)Attribute.GetCustomAttribute(
            typeof(Healthy.Shared.IntegrationEvents.Patient.PatientAdminActionRecordedIntegrationEvent), typeof(EventClassificationAttribute))!)
            .Classification.ShouldBe(DataClassification.Internal);

    [Fact]
    public void Given_StaffEvents_When_ReadingAttribute_Then_OnlyEventsCarryingEmailsArePersonal()
    {
        // D8 : l'e-mail d'un professionnel figure dans deux événements seulement, classés personal ; sauf `staff.professional-profile-changed` (public, itération 14), les autres événements de Staff sont internal.
        var personal = new[] { "ProfessionalRegisteredIntegrationEvent", "MemberInvitedIntegrationEvent" };
        var events = typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t) && t.Namespace == "Healthy.Shared.IntegrationEvents.Staff")
            .ToList();

        events.ShouldNotBeEmpty();
        foreach (var type in events)
        {
            var expected = personal.Contains(type.Name) ? DataClassification.Personal : type.Name == "ProfessionalProfileChangedIntegrationEvent" ? DataClassification.Public : DataClassification.Internal;
            ((EventClassificationAttribute)Attribute.GetCustomAttribute(type, typeof(EventClassificationAttribute))!).Classification.ShouldBe(expected, type.Name);
        }
    }
}
