using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Shared.Testing.Architecture;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Directory.ArchitectureTests;

/// <summary>
/// Règles d'architecture du service Directory (chantier 5.A), appliquées aux assemblies Domain, Application, Infrastructure et Api. Les règles sont définies dans
/// <c>Healthy.Shared.Testing.Architecture</c>. Les handlers de commande écrivent l'outbox directement par <c>IOutboxWriter</c> (pas d'événement de domaine,
/// comme Notification) : <c>HasDomainEvents</c> vaut donc <see langword="false"/>.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.Directory",
        Domain: typeof(global::Healthy.Directory.Domain.Establishment).Assembly,
        Application: typeof(global::Healthy.Directory.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.Directory.Infrastructure.DependencyInjection).Assembly,
        Api: typeof(global::Program).Assembly,
        HasDomainEvents: false);

    private static readonly System.Reflection.Assembly[] AllAssemblies = [Service.Domain, Service.Application, Service.Infrastructure, Service.Api];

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

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt()
    {
        MessagingRules.NoMediatRDependency(Service.Domain, Service.Application, Service.Infrastructure, Service.Api).ThrowIfFailed();
    }

    // Règle 9.E.1 : toute entité qui expose EstablishmentId implémente IEstablishmentScoped. Exception figée (itération 14, D3) : les deux projections publiques qui portent
    // l'établissement comme simple donnée (`SearchEntry`, `PublicAct`) sont hors RLS ; la liste de ces tables est elle-même figée par PublicTablesArchitectureTests.
    private static readonly string[] PublicTablesExposingEstablishmentId =
    [
        "Healthy.Directory.Domain.SearchEntry",
        "Healthy.Directory.Domain.PublicAct"
    ];

    [Fact]
    public void Given_EntitiesExposingEstablishmentId_When_CheckingMarker_Then_AllImplementIEstablishmentScoped()
    {
        EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([Service.Domain, Service.Infrastructure], PublicTablesExposingEstablishmentId).ThrowIfFailed();
    }

    // Règle 9.E.2 : aucun appel à IgnoreQueryFilters() (Directory n'a aucune exception).
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIgnoreQueryFilters_Then_NoCallAtAll()
    {
        EstablishmentRules.NoIgnoreQueryFiltersCall(AllAssemblies, []).ThrowIfFailed();
    }

    // Règle 9.M.1 : tout événement d'intégration porte [EventClassification].
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIntegrationEvents_Then_EveryEventTypeIsClassified()
    {
        MessagingRules.IntegrationEventsAreClassified(AllAssemblies).ThrowIfFailed();
    }

    // Règle 11.A.1 : IAccessGuard n'est utilisé que par des gestionnaires de la couche Application.
    [Fact]
    public void Given_ServiceAssemblies_When_CheckingAccessGuardUsage_Then_OnlyApplicationHandlersUseIt()
    {
        AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers(AllAssemblies, Service.ApplicationNamespace).ThrowIfFailed();
    }

    // Exception documentée (itération 12, D3) : le rôle système healthy_directory_system, qui traverse la RLS par deux vues en lecture seule, n'est utilisé que par
    // le DirectorySystemDbContext et par les lecteurs qui l'emploient (plus l'enregistrement en DI) ; RCT-12-20 : troisième vue et troisième lecteur. Aucune autre classe ne doit y toucher.
    [Fact]
    public void Given_InfrastructureAssembly_When_CheckingTheSystemContext_Then_OnlyTheThreeReadersAndTheRegistrationUseIt()
    {
        var users = Types.InAssembly(Service.Infrastructure)
            .That().HaveDependencyOn(typeof(DirectorySystemDbContext).FullName!)
            .GetTypes()
            .Select(type => type.Name)
            .Where(name => !name.StartsWith("<", StringComparison.Ordinal) && !name.Contains("PendingEstablishmentVerificationRow", StringComparison.Ordinal) && !name.Contains("PractitionerEstablishmentRow", StringComparison.Ordinal) && !name.Contains("AdminEstablishmentSearchRow", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        users.ShouldBe(["AdminEstablishmentSearchReader", "DependencyInjection", "DirectorySystemDbContext", "PendingVerificationReader", "PractitionerEstablishmentLookup"]);
    }

    [Fact]
    public void Given_OtherLayers_When_CheckingTheSystemContext_Then_NoneReferencesIt()
    {
        foreach (var assembly in new[] { Service.Domain, Service.Application, Service.Api })
        {
            Types.InAssembly(assembly).That().HaveDependencyOn(typeof(DirectorySystemDbContext).FullName!).GetTypes().ShouldBeEmpty(assembly.GetName().Name);
        }
    }

    [Fact]
    public void Given_Repositories_When_CheckingTheirContext_Then_TheyUseTheRlsContextOnly()
    {
        var offenders = Types.InAssembly(Service.Infrastructure)
            .That().ResideInNamespace("Healthy.Directory.Infrastructure.Persistence.Repositories")
            .And().HaveDependencyOn(typeof(DirectorySystemDbContext).FullName!)
            .GetTypes();

        offenders.ShouldBeEmpty();
    }
}
