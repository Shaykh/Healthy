using Healthy.Shared.Testing.Architecture;

namespace Healthy.Payment.ArchitectureTests;

/// <summary>Règles d'architecture partagées appliquées au service Payment.</summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.Payment",
        Domain: typeof(global::Healthy.Payment.Domain.PaymentTransaction).Assembly,
        Application: typeof(global::Healthy.Payment.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.Payment.Infrastructure.DependencyInjection).Assembly,
        Api: typeof(global::Program).Assembly,
        HasDomainEvents: false);

    [Fact]
    public void Given_DomainLayer_When_CheckingDependencies_Then_ItDependsOnNoOtherLayerNorEfCoreNorMediatR() =>
        LayerRules.DomainIsIndependent(Service).ThrowIfFailed();

    [Fact]
    public void Given_ApplicationLayer_When_CheckingDependencies_Then_ItDoesNotDependOnInfrastructureApiOrEfCore() =>
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Service).ThrowIfFailed();

    [Fact]
    public void Given_ServiceLayers_When_CheckingDependencies_Then_NoneDependsOnAnotherService() =>
        LayerRules.NoDependencyOnOtherServices(Service).ThrowIfFailed();

    [Fact]
    public void Given_CommandsAndQueries_When_CheckingValidators_Then_EachHasAValidator() =>
        ConventionRules.EveryCommandAndQueryHasValidator(Service, CqrsConventions.Default).ThrowIfFailed();

    [Fact]
    public void Given_HandlersAndValidators_When_CheckingConventions_Then_TheyAreSealedAndWellNamed() =>
        ConventionRules.HandlersAndValidatorsFollowConventions(Service, CqrsConventions.Default).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt() =>
        MessagingRules.NoMediatRDependency(Service.Domain, Service.Application, Service.Infrastructure, Service.Api).ThrowIfFailed();

    // Les lignes des vues de supervision portent l'établissement sans être des entités sous filtre : elles ne sont lues que par le rôle healthy_payment_system.
    [Fact]
    public void Given_EntitiesExposingEstablishmentId_When_CheckingMarker_Then_AllImplementIEstablishmentScoped() =>
        EstablishmentRules.EntitiesWithEstablishmentIdAreScoped(
            [Service.Domain, Service.Infrastructure],
            [
                typeof(Healthy.Payment.Infrastructure.Persistence.PlatformPaymentRow).FullName!,
                typeof(Healthy.Payment.Domain.Repositories.PaymentFilter).FullName!,
                typeof(Healthy.Payment.Domain.Repositories.PaymentKey).FullName!,
                typeof(Healthy.Payment.Domain.Repositories.RefundKey).FullName!
            ]).ThrowIfFailed();

    // Les lectures patient traversent les établissements et les personnes à charge, les tâches traversent les établissements : le filtre global ne peut pas
    // les exprimer. La RLS les borne (patient et responsables, ou portée système en lecture seule) et les prédicats sont explicites.
    private static readonly string[] IgnoreQueryFiltersAllowList =
    [
        "Healthy.Payment.Infrastructure.Persistence.Repositories.PaymentRepository",
        "Healthy.Payment.Infrastructure.Persistence.Repositories.RefundRepository",
        "Healthy.Payment.Infrastructure.Persistence.Repositories.PayableAppointmentRepository"
    ];

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIgnoreQueryFilters_Then_NoCallOutsideTheAllowList() =>
        EstablishmentRules.NoIgnoreQueryFiltersCall([Service.Domain, Service.Application, Service.Infrastructure, Service.Api], IgnoreQueryFiltersAllowList).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIntegrationEvents_Then_EveryEventTypeIsClassified() =>
        MessagingRules.IntegrationEventsAreClassified([Service.Domain, Service.Application, Service.Infrastructure, Service.Api]).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingAccessGuardUsage_Then_OnlyApplicationHandlersUseIt() =>
        AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers([Service.Domain, Service.Application, Service.Infrastructure, Service.Api], Service.ApplicationNamespace).ThrowIfFailed();
}
