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

        // 16 événements historiques + 13 de l'itération 12 (Directory : 8, Compliance : 1, Staff : 4 consommés par Directory et Compliance ; 5 de Staff publiés à la Task 7 : 35 au total avec staff.professional-verification-withdrawn, décision du point d'arrêt 3).
        assembly.GetTypes().Count(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t)).ShouldBe(35);
    }

    [Theory]
    [InlineData("Healthy.Shared.IntegrationEvents.Patient", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.Appointment", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.Billing", DataClassification.Personal)]
    [InlineData("Healthy.Shared.IntegrationEvents.MedicalRecords", DataClassification.Health)]
    [InlineData("Healthy.Shared.IntegrationEvents.Inventory", DataClassification.Internal)]
    public void Given_EventNamespace_When_ReadingAttribute_Then_ClassificationMatchesDecisionD6(string ns, DataClassification expected)
    {
        var events = typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t) && t.Namespace == ns)
            .ToList();

        events.ShouldNotBeEmpty();
        events.ShouldAllBe(t => ((EventClassificationAttribute)Attribute.GetCustomAttribute(t, typeof(EventClassificationAttribute))!).Classification == expected);
    }

    [Fact]
    public void Given_StaffEvents_When_ReadingAttribute_Then_OnlyEventsCarryingEmailsArePersonal()
    {
        // D8 : l'e-mail d'un professionnel figure dans deux événements seulement, classés personal ; tous les autres événements de Staff sont internal.
        var personal = new[] { "ProfessionalRegisteredIntegrationEvent", "MemberInvitedIntegrationEvent" };
        var events = typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t) && t.Namespace == "Healthy.Shared.IntegrationEvents.Staff")
            .ToList();

        events.ShouldNotBeEmpty();
        foreach (var type in events)
        {
            var expected = personal.Contains(type.Name) ? DataClassification.Personal : DataClassification.Internal;
            ((EventClassificationAttribute)Attribute.GetCustomAttribute(type, typeof(EventClassificationAttribute))!).Classification.ShouldBe(expected, type.Name);
        }
    }
}
