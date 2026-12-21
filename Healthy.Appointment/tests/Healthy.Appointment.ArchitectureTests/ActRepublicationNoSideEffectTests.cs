using Healthy.Shared.IntegrationEvents.Staff;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Appointment.ArchitectureTests;

/// <summary>
/// REV-14-003, reformulé à l'itération 15 : la republication de <c>staff.act-changed</c> par la commande d'exploitation <c>republish-directory</c> de Staff ne doit modifier
/// ni un rendez-vous ni une période occupée dans Appointment. Depuis D4, Appointment consomme <c>staff.act-changed</c> pour tenir la projection <c>acts</c> (durée, réservation en ligne) :
/// l'ancien test (« aucun consommateur ») n'a plus de sens. Il est remplacé par la même intention : seuls le consommateur et la projection <c>acts</c> dépendent de
/// <see cref="ActChangedIntegrationEvent"/>, et ce consommateur ne dépend ni de l'agrégat <c>Appointment</c>, ni de son dépôt, ni de l'entité des périodes occupées (<c>slots</c>),
/// ni d'aucune méthode de lecture ou d'écriture des périodes occupées. L'idempotence du rejeu est en plus prouvée par les tests du consommateur (CT-15-014).
/// </summary>
public sealed class ActRepublicationNoSideEffectTests
{
    private static readonly System.Reflection.Assembly[] Assemblies =
    [
        typeof(global::Healthy.Appointment.Domain.Aggregates.Appointment).Assembly,
        typeof(global::Healthy.Appointment.Application.DependencyInjection).Assembly,
        typeof(global::Healthy.Appointment.Infrastructure.DependencyInjection).Assembly,
        typeof(global::Program).Assembly
    ];

    [Fact]
    public void Given_AppointmentAssemblies_When_LookingForTypesUsingStaffActChanged_Then_OnlyTheActProjectionConsumerExists()
    {
        var types = Types.InAssemblies(Assemblies).That().HaveDependencyOn(typeof(ActChangedIntegrationEvent).FullName!).GetTypes()
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToList();

        // Le consommateur et le câblage de l'abonnement (DependencyInjection de l'Application et de l'Infrastructure).
        types.ShouldBe(["ActChangedIntegrationEventHandler", "DependencyInjection", "DependencyInjection"]);
    }

    [Fact]
    public void Given_TheActChangedConsumer_When_CheckingItsDependencies_Then_ItNeverTouchesAppointmentsOrOccupiedPeriods()
    {
        var consumer = typeof(global::Healthy.Appointment.Application.IntegrationEvents.ActChangedIntegrationEventHandler);

        var forbidden = Types.InAssemblies([consumer.Assembly]).That().HaveName(consumer.Name)
            .Should().NotHaveDependencyOnAny(
                typeof(global::Healthy.Appointment.Domain.Aggregates.Appointment).FullName!,
                typeof(global::Healthy.Appointment.Domain.Repositories.IAppointmentRepository).FullName!,
                typeof(global::Healthy.Appointment.Domain.Agenda.OccupiedSlot).FullName!)
            .GetResult();

        forbidden.IsSuccessful.ShouldBeTrue("The staff.act-changed consumer must not depend on the appointment aggregate nor on occupied periods.");
        CalledRepositoryMethods(consumer).ShouldAllBe(name => !name.Contains("Occupied", StringComparison.Ordinal) && !name.Contains("Rule", StringComparison.Ordinal),
            "The staff.act-changed consumer may only touch the acts projection.");
    }

    [Fact]
    public void Given_AppointmentSources_When_LookingForTheRoutingKey_Then_ItIsBoundOnlyByTheSubscriptionWiringAndTheConsumer()
    {
        var root = FindRepositoryRoot();
        var offenders = Directory.EnumerateFiles(Path.Combine(root, "Healthy.Appointment", "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("staff.act-changed", StringComparison.Ordinal))
            .Select(f => Path.GetFileName(f))
            .Where(name => name is not ("DependencyInjection.cs" or "ActChangedIntegrationEventHandler.cs" or "AgendaAct.cs"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    /// <summary>Noms des méthodes de <c>IAgendaRepository</c> appelées par le type (y compris ses machines à états asynchrones), lues dans l'IL.</summary>
    private static IReadOnlyList<string> CalledRepositoryMethods(Type type)
    {
        using var module = ModuleDefinition.ReadModule(type.Assembly.Location);
        return module.GetTypes()
            .Where(t => t.FullName == type.FullName || (t.DeclaringType is not null && t.DeclaringType.FullName == type.FullName))
            .SelectMany(t => t.Methods.Where(m => m.HasBody))
            .SelectMany(m => m.Body.Instructions)
            .Where(i => i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call)
            .Select(i => i.Operand as MethodReference)
            .Where(r => r is not null && r.DeclaringType.Name == "IAgendaRepository")
            .Select(r => r!.Name)
            .Distinct()
            .ToList();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "global.json")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root (global.json) not found.");
    }
}
