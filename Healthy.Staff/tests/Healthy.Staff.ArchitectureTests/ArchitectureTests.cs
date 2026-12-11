using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Architecture;
using Healthy.Staff.Domain;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Staff.ArchitectureTests;

/// <summary>
/// Règles d'architecture du service Staff (chantier 5.A), appliquées aux assemblies Domain, Application, Infrastructure
/// et Api. Les règles sont définies dans <c>Healthy.Shared.Testing.Architecture</c>.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.Staff",
        Domain: typeof(global::Healthy.Staff.Domain.Aggregates.Staff).Assembly,
        Application: typeof(global::Healthy.Staff.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.Staff.Infrastructure.DependencyInjection).Assembly,
        Api: typeof(global::Program).Assembly,
        HasDomainEvents: true);

    [Fact]
    public void Given_DomainLayer_When_CheckingDependencies_Then_ItDependsOnNoOtherLayerNorEfCoreNorMediatR()
    {
        LayerRules.DomainIsIndependent(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_ApplicationLayer_When_CheckingDependencies_Then_ItDoesNotDependOnInfrastructureApiOrEfCore()
    {
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_ServiceLayers_When_CheckingDependencies_Then_NoneDependsOnAnotherService()
    {
        LayerRules.NoDependencyOnOtherServices(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_DomainEventHandlers_When_CheckingDependencies_Then_NoneUsesMessagePublisher()
    {
        MessagingRules.DomainEventHandlersUseOutbox(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_CommandsAndQueries_When_CheckingValidators_Then_EachHasAValidator()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Service, CqrsConventions.Default).ThrowIfFailed();
    }

    [Fact]
    public void Given_HandlersAndValidators_When_CheckingConventions_Then_TheyAreSealedAndWellNamed()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Service, CqrsConventions.Default).ThrowIfFailed();
    }

    // Règle 5.A.7 : aucune dépendance à MediatR (activée à la fin de l'itération 05).
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt()
    {
        MessagingRules.NoMediatRDependency(Service.Domain, Service.Application, Service.Infrastructure, Service.Api).ThrowIfFailed();
    }

    // Règle 9.E.1 (itération 09) : toute entité qui expose EstablishmentId implémente IEstablishmentScoped (aucune exception).
    [Fact]
    public void Given_EntitiesExposingEstablishmentId_When_CheckingMarker_Then_AllImplementIEstablishmentScoped()
    {
        EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([Service.Domain, Service.Infrastructure]).ThrowIfFailed();
    }

    // Règle 9.E.2 (itération 09, D12) : aucun appel à IgnoreQueryFilters() hors liste d'autorisation, par analyse des corps de méthodes.
    // Dette consignée (note de l'itération 09) : contournement du filtre de suppression logique pour le numéro annuel (index unique).
    // Ce n'est pas un filtre d'établissement ; à réexaminer quand l'entité devient IEstablishmentScoped.
    private static readonly string[] SoftDeleteAllowList =
    [
        "Healthy.Staff.Infrastructure.Persistence.Repositories.StaffRepository.GetNextEmployeeNumberInYearAsync"
    ];
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIgnoreQueryFilters_Then_NoCallOutsideTheAllowList()
    {
        EstablishmentRules.NoIgnoreQueryFiltersCall([Service.Domain, Service.Application, Service.Infrastructure, Service.Api], SoftDeleteAllowList).ThrowIfFailed();
    }

    // Règle 9.M.1 (itération 09, D6) : tout type d'événement d'intégration porte [EventClassification] ; les événements sont définis dans
    // Healthy.Shared.IntegrationEvents (contrôlés par les tests de Shared), un service qui en définirait un serait détecté ici.
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIntegrationEvents_Then_EveryEventTypeIsClassified()
    {
        MessagingRules.IntegrationEventsAreClassified([Service.Domain, Service.Application, Service.Infrastructure, Service.Api]).ThrowIfFailed();
    }

    // Règle 11.A.1 (itération 11, D9) : IAccessGuard n'est utilisé que par des gestionnaires de la couche Application.
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingAccessGuardUsage_Then_OnlyApplicationHandlersUseIt()
    {
        AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers([Service.Domain, Service.Application, Service.Infrastructure, Service.Api], Service.ApplicationNamespace).ThrowIfFailed();
    }

    // Exception documentée (itération 12, D13) : MembershipLink est la seule entité transverse qui référence un établissement. Elle ne porte que des identifiants,
    // des rôles et un statut (aucune adresse, aucun nom) et n'est lue que par la synchronisation Keycloak (Task 8), la recherche du support et l'octroi de practitioner.
    // Exception acceptée au point d'arrêt 3 (09/12/2026) et documentée au DAT § 3. Toute nouvelle lecture fait échouer ce test : elle doit être validée explicitement.
    [Fact]
    public void Given_ApplicationAssembly_When_CheckingMembershipLinkReaders_Then_OnlyTheDocumentedReadersUseIt()
    {
        var readers = Types.InAssembly(Service.Application)
            .That().HaveDependencyOn(typeof(MembershipLink).FullName!)
            .GetTypes()
            .Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        readers.ShouldBe(["PlatformMappings", "ProfessionalIdentitySynchronizer", "ProfessionalVerifiedIntegrationEventHandler", "SupportSearchProfessionalsQueryHandler"]);
    }

    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingMembershipLinkAccess_Then_OnlyTheMembershipRepositoryAndTheContextUseIt()
    {
        var users = Types.InAssembly(Service.Infrastructure)
            .That().HaveDependencyOn(typeof(MembershipLink).FullName!)
            .GetTypes()
            .Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal) && !name.StartsWith("AddProfessionals", StringComparison.Ordinal) && !name.Contains("Snapshot", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        users.ShouldBe(["MembershipLinkConfiguration", "MembershipRepository", "StaffDbContext"]);
    }

    [Fact]
    public void Given_DomainAssembly_When_CheckingMultiEstablishmentEntities_Then_MembershipAndActAreScoped()
    {
        typeof(IEstablishmentScoped).IsAssignableFrom(typeof(Membership)).ShouldBeTrue();
        typeof(IEstablishmentScoped).IsAssignableFrom(typeof(Act)).ShouldBeTrue();
        typeof(IEstablishmentScoped).IsAssignableFrom(typeof(MembershipLink)).ShouldBeFalse();
    }

    // D7 : le secret du client healthy-staff-admin n'est lu que par l'adaptateur Keycloak (qui ne le journalise ni ne le met dans une exception, voir ses tests) et par la liaison de configuration.
    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingKeycloakAdminOptions_Then_OnlyTheAdapterAndTheRegistrationReadThem()
    {
        var readers = Types.InAssembly(Service.Infrastructure)
            .That().HaveDependencyOn(typeof(Healthy.Staff.Infrastructure.Identity.KeycloakAdminOptions).FullName!)
            .GetTypes()
            .Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        readers.ShouldBe(["DependencyInjection", "KeycloakProfessionalIdentityAdmin"]);
    }
}
