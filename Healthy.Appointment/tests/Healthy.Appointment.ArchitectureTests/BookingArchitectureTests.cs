using Healthy.Appointment.Application.Booking;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Appointment.ArchitectureTests;

/// <summary>
/// Règles propres à la réservation (itération 16, D1, D12, V13). Exception documentée : la portée système <see cref="IAppointmentSystemAccess"/> (liste d'attente de tous les patients) n'est
/// demandée que par les types nommés ci-dessous, chacun pour un motif de <see cref="AppointmentSystemReason"/> ; toute nouvelle utilisation fait échouer ces tests et impose de la nommer et de la justifier dans la note de réalisation.
/// </summary>
public sealed class BookingArchitectureTests
{
    private static readonly System.Reflection.Assembly Domain = typeof(global::Healthy.Appointment.Domain.Aggregates.Appointment).Assembly;
    private static readonly System.Reflection.Assembly Application = typeof(global::Healthy.Appointment.Application.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly Infrastructure = typeof(global::Healthy.Appointment.Infrastructure.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly Api = typeof(global::Program).Assembly;

    private static List<string> UsersIn(System.Reflection.Assembly assembly, string dependency) =>
        Types.InAssembly(assembly).That().HaveDependencyOn(dependency).GetTypes()
            .Select(type => type.DeclaringType ?? type).Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal).ToList();

    [Fact]
    public void Given_ApplicationAssembly_When_CheckingTheSystemScopePort_Then_OnlyTheNamedTypesUseIt()
    {
        UsersIn(Application, typeof(IAppointmentSystemAccess).FullName!).ShouldBe(
        [
            "CancelAppointmentCommandHandler",
            "PatientAccountDeletedIntegrationEventHandler",
            "PaymentHoldExpiryService",
            "PaymentSucceededIntegrationEventHandler",
            "ProfessionalSuspendedIntegrationEventHandler",
            "RescheduleAppointmentCommandHandler",
            "WaitlistOfferExpiryService"
        ]);
    }

    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingTheSystemScopePort_Then_OnlyTheImplementationTheInterceptorAndTheRegistrationUseIt()
    {
        UsersIn(Infrastructure, typeof(IAppointmentSystemAccess).FullName!).ShouldBe(["AppointmentSystemAccess", "DependencyInjection"]);
        UsersIn(Infrastructure, typeof(global::Healthy.Appointment.Infrastructure.Persistence.AppointmentSystemAccess).FullName!)
            .ShouldBe(["AppointmentSystemAccess", "AppointmentSystemRlsInterceptor", "DependencyInjection"]);
    }

    [Fact]
    public void Given_DomainAndApiAssemblies_When_CheckingTheSystemScopePort_Then_NeitherReferencesIt()
    {
        UsersIn(Domain, typeof(IAppointmentSystemAccess).FullName!).ShouldBeEmpty();
        UsersIn(Api, typeof(IAppointmentSystemAccess).FullName!).ShouldBeEmpty();
    }

    [Fact]
    public void Given_TheReasonsOfTheSystemScope_When_Listing_Then_TheClosedListIsTheDocumentedOne()
    {
        Enum.GetNames<AppointmentSystemReason>().ShouldBe(["WaitlistSlotRelease", "WaitlistOfferTask", "ProfessionalSuspension", "AccountDeletion", "PaymentHoldExpiry", "PaymentResult"]);
    }

    [Fact]
    public void Given_DomainAssembly_When_LookingForTheOldAppointmentModel_Then_ItIsGone()
    {
        Domain.GetTypes().Select(t => t.Namespace).ShouldNotContain("Healthy.Appointment.Domain.ValueObjects");
        Domain.GetTypes().Select(t => t.Name).ShouldNotContain("AppointmentTime");
        Domain.GetTypes().Select(t => t.Name).ShouldNotContain("StaffId");
        Application.GetTypes().Select(t => t.Name).ShouldNotContain("CreateAppointmentCommand");
    }
}
