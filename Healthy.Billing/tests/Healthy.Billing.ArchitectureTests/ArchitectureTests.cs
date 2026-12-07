using Healthy.Shared.Testing.Architecture;

namespace Healthy.Billing.ArchitectureTests;

/// <summary>
/// Règles d'architecture du service Billing (chantier 5.A), appliquées aux assemblies Domain, Application, Infrastructure
/// et Api. Les règles sont définies dans <c>Healthy.Shared.Testing.Architecture</c>.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.Billing",
        Domain: typeof(global::Healthy.Billing.Domain.Aggregates.Invoice).Assembly,
        Application: typeof(global::Healthy.Billing.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.Billing.Infrastructure.DependencyInjection).Assembly,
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
    // Dette consignée (note de l'itération 09) : contournement du filtre de suppression logique pour l'index unique du rendez-vous et le numéro annuel.
    // Ce n'est pas un filtre d'établissement ; à réexaminer quand l'entité devient IEstablishmentScoped.
    private static readonly string[] SoftDeleteAllowList =
    [
        "Healthy.Billing.Infrastructure.Persistence.Repositories.InvoiceRepository.GetByAppointmentIdAsync",
        "Healthy.Billing.Infrastructure.Persistence.Repositories.InvoiceRepository.GetNextInvoiceNumberInYearAsync"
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
}
