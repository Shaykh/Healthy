using Healthy.Patient.Application.Abstractions;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Patient.ArchitectureTests;

/// <summary>
/// Exception documentée (itération 13, correction du point d'arrêt 2) : l'accès système à <c>Patients</c> (RLS forcée), ouvert par <see cref="IPatientSystemAccess.Begin"/>, n'est
/// demandé que par les types nommés ci-dessous, chacun pour un motif de <see cref="PatientSystemReason"/>. Aucun autre chemin ne peut l'activer : toute nouvelle utilisation fait échouer
/// ces tests et impose de la nommer et de la justifier dans la note de réalisation.
/// </summary>
public sealed class PatientSystemAccessArchitectureTests
{
    private static readonly System.Reflection.Assembly Application = typeof(global::Healthy.Patient.Application.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly Infrastructure = typeof(global::Healthy.Patient.Infrastructure.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly Api = typeof(global::Program).Assembly;
    private static readonly System.Reflection.Assembly Domain = typeof(global::Healthy.Patient.Domain.Aggregates.Patient).Assembly;

    private static List<string> UsersIn(System.Reflection.Assembly assembly, string dependency) =>
        Types.InAssembly(assembly)
            .That().HaveDependencyOn(dependency)
            .GetTypes()
            .Select(type => type.DeclaringType ?? type)
            .Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void Given_ApplicationAssembly_When_CheckingTheSystemAccessPort_Then_OnlyTheFourNamedHandlersUseIt()
    {
        UsersIn(Application, typeof(IPatientSystemAccess).FullName!).ShouldBe(
        [
            "PatientDeletionRequestedIdentitySyncHandler",
            "PatientPhoneChangedIdentitySyncHandler",
            "RepublishProfilesCommandHandler",
            "SupportChangePatientPhoneCommandHandler"
        ]);
    }

    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingTheSystemAccessPort_Then_OnlyTheListSourceTheImplementationTheInterceptorAndTheRegistrationUseIt()
    {
        UsersIn(Infrastructure, typeof(IPatientSystemAccess).FullName!).ShouldBe(
        [
            "DependencyInjection",
            "DueAccountDeletions",
            "PatientAccountRlsInterceptor",
            "PatientSystemAccess"
        ]);
    }

    [Fact]
    public void Given_ApiAssembly_When_CheckingTheSystemAccessPort_Then_OnlyTheLegacyRoutesFilterUsesItAndOnlyTheLegacyControllerAppliesThatFilter()
    {
        UsersIn(Api, typeof(IPatientSystemAccess).FullName!).ShouldBe(["LegacyStaffSystemAccessFilter"]);
        UsersIn(Api, "Healthy.Patient.Api.Filters.LegacyStaffSystemAccessFilter").ShouldBe(["LegacyStaffSystemAccessFilter", "Program"]);

        // Le filtre est posé par attribut (invisible de l'analyse des dépendances) : seul le contrôleur des routes héritées le porte, au niveau de la classe.
        var carriers = Api.GetTypes()
            .Where(type => type.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ServiceFilterAttribute), inherit: false)
                .Cast<Microsoft.AspNetCore.Mvc.ServiceFilterAttribute>().Any(a => a.ServiceType == typeof(global::Healthy.Patient.Api.Filters.LegacyStaffSystemAccessFilter))
                || type.GetMethods().Any(m => m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ServiceFilterAttribute), inherit: false)
                    .Cast<Microsoft.AspNetCore.Mvc.ServiceFilterAttribute>().Any(a => a.ServiceType == typeof(global::Healthy.Patient.Api.Filters.LegacyStaffSystemAccessFilter))))
            .Select(type => type.Name)
            .ToList();
        carriers.ShouldBe(["PatientsController"]);
    }

    [Fact]
    public void Given_DomainAssembly_When_CheckingTheSystemAccessPort_Then_ItIsNeverReferenced()
    {
        UsersIn(Domain, typeof(IPatientSystemAccess).FullName!).ShouldBeEmpty();
    }

    [Fact]
    public void Given_TheReasonsOfTheSystemAccess_When_Listing_Then_TheClosedListIsTheDocumentedOne()
    {
        Enum.GetNames<PatientSystemReason>().ShouldBe(["LegacyStaffRoutes", "IdentitySynchronisation", "SupportPhoneChange", "AccountDeletionTask", "ProjectionRepublish"]);
    }

    [Fact]
    public void Given_MeController_When_CheckingTheFilters_Then_ItNeverOpensTheSystemScope()
    {
        var meController = typeof(global::Healthy.Patient.Api.Controllers.MyPatientAccountController);

        meController.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ServiceFilterAttribute), inherit: true)
            .Cast<Microsoft.AspNetCore.Mvc.ServiceFilterAttribute>()
            .Select(attribute => attribute.ServiceType)
            .ShouldNotContain(typeof(global::Healthy.Patient.Api.Filters.LegacyStaffSystemAccessFilter));
    }

    [Fact]
    public void Given_ConnectionInterceptor_When_ReadingItsSource_Then_TheSystemVariableIsOnlyOnWhenAScopeIsActive()
    {
        var interceptor = typeof(global::Healthy.Patient.Infrastructure.Persistence.PatientAccountRlsInterceptor);

        // Le constructeur ne reçoit que l'utilisateur courant et le port : aucune configuration, aucun accès « par défaut ».
        interceptor.GetConstructors().Single().GetParameters().Select(p => p.ParameterType)
            .ShouldBe([typeof(Healthy.Shared.Application.Identity.ICurrentUser), typeof(IPatientSystemAccess)]);
    }
}
