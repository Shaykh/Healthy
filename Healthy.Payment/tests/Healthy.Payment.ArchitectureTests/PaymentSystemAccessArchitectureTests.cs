using Healthy.Payment.Application.Ports;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Payment.ArchitectureTests;

/// <summary>
/// La portée système de Payment (lecture seule de tous les établissements) n'est demandée que par les types nommés ci-dessous, chacun pour un motif fermé de
/// <see cref="PaymentSystemReason"/>. Toute nouvelle utilisation fait échouer ces tests.
/// </summary>
public sealed class PaymentSystemAccessArchitectureTests
{
    private static List<string> UsersIn(System.Reflection.Assembly assembly, string dependency) =>
        Types.InAssembly(assembly).That().HaveDependencyOn(dependency).GetTypes()
            .Select(type => type.DeclaringType ?? type).Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal).ToList();

    [Fact]
    public void Given_ApplicationAssembly_When_CheckingTheSystemScopePort_Then_OnlyTheNamedTypesUseIt() =>
        UsersIn(typeof(global::Healthy.Payment.Application.DependencyInjection).Assembly, typeof(IPaymentSystemAccess).FullName!).ShouldBe(
        [
            "InitiatePaymentCommandHandler",
            "PatientAccountDeletedIntegrationEventHandler",
            "PaymentReconciliation",
            "ReceivePaymentNotificationCommandHandler",
            "RefundFollowUp"
        ]);

    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingTheSystemScopePort_Then_OnlyTheImplementationAndRegistrationUseIt()
    {
        var infrastructure = typeof(global::Healthy.Payment.Infrastructure.DependencyInjection).Assembly;

        UsersIn(infrastructure, typeof(IPaymentSystemAccess).FullName!).ShouldBe(["DependencyInjection", "PaymentSystemAccess"]);
    }

    [Fact]
    public void Given_ApiAssembly_When_CheckingTheSystemScopePort_Then_ItIsNotReferenced() =>
        UsersIn(typeof(global::Program).Assembly, typeof(IPaymentSystemAccess).FullName!).ShouldBeEmpty();

    [Fact]
    public void Given_TheReasonsOfTheSystemScope_When_Listing_Then_TheClosedListIsTheDocumentedOne() =>
        Enum.GetNames<PaymentSystemReason>().ShouldBe(["OwnershipCheck", "NotificationLookup", "Reconciliation", "RefundFollowUp", "AccountDeletion"]);
}
