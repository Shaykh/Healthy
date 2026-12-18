using Healthy.Shared.IntegrationEvents.Staff;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Appointment.ArchitectureTests;

/// <summary>
/// REV-14-003 : la republication de <c>staff.act-changed</c> par la commande d'exploitation <c>republish-directory</c> de Staff ne doit avoir aucun effet dans Appointment.
/// Le catalogue cite Appointment (durées) comme consommateur prévu, mais aucun consommateur n'est réalisé : aucun type d'Appointment ne dépend de
/// <see cref="ActChangedIntegrationEvent"/> et aucune file d'Appointment n'est liée à <c>staff.act-changed</c>. Un rendez-vous ou un créneau ne peut donc pas être modifié
/// par cette republication. Ce test échoue le jour où un consommateur est ajouté : il faut alors prouver son idempotence et adapter le runbook.
/// </summary>
public sealed class ActRepublicationNoSideEffectTests
{
    [Fact]
    public void Given_AppointmentAssemblies_When_LookingForAStaffActChangedConsumer_Then_NoneExists()
    {
        var assemblies = new[]
        {
            typeof(global::Healthy.Appointment.Domain.Aggregates.Appointment).Assembly,
            typeof(global::Healthy.Appointment.Application.DependencyInjection).Assembly,
            typeof(global::Healthy.Appointment.Infrastructure.DependencyInjection).Assembly,
            typeof(global::Program).Assembly
        };

        var result = Types.InAssemblies(assemblies).That().HaveDependencyOn(typeof(ActChangedIntegrationEvent).FullName!).GetTypes();

        result.ShouldBeEmpty("Appointment consumes no staff.act-changed event: republishing the acts must not touch appointments or slots.");
    }

    [Fact]
    public void Given_AppointmentSources_When_LookingForTheRoutingKey_Then_ItIsNeverBound()
    {
        var root = FindRepositoryRoot();
        var offenders = Directory.EnumerateFiles(Path.Combine(root, "Healthy.Appointment", "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("staff.act-changed", StringComparison.Ordinal))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "global.json")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root (global.json) not found.");
    }
}
