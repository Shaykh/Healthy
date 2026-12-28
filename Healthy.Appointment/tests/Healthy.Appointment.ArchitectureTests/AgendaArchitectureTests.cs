using Healthy.Appointment.Infrastructure.Persistence;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Appointment.ArchitectureTests;

/// <summary>Règles propres à l'agenda (itération 15, D5) : le rôle système traverse la RLS par une seule vue, lue par un seul lecteur.</summary>
public sealed class AgendaArchitectureTests
{
    private static readonly System.Reflection.Assembly Infrastructure = typeof(global::Healthy.Appointment.Infrastructure.DependencyInjection).Assembly;

    // Exception documentée (itération 15, D5) : le rôle système healthy_appointment_system, qui traverse la RLS par la vue professional_availability_windows,
    // n'est utilisé que par AppointmentSystemDbContext, son lecteur et l'enregistrement en DI. Aucune autre classe ne doit y toucher.
    [Fact]
    public void Given_InfrastructureTypes_When_LookingForTheSystemContext_Then_OnlyTheWindowsReaderAndTheDependencyInjectionUseIt()
    {
        var users = Types.InAssembly(Infrastructure).That().HaveDependencyOn(typeof(AppointmentSystemDbContext).FullName!).GetTypes()
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToList();

        users.ShouldBe(["AppointmentSystemDbContext", "DependencyInjection", "ProfessionalWindowsReader", "SupportAppointmentsReader"]);
    }

    [Fact]
    public void Given_OtherLayers_When_LookingForTheSystemContext_Then_NoneDependsOnIt()
    {
        foreach (var assembly in new[]
                 {
                     typeof(global::Healthy.Appointment.Domain.Aggregates.Appointment).Assembly,
                     typeof(global::Healthy.Appointment.Application.DependencyInjection).Assembly,
                     typeof(global::Program).Assembly
                 })
            Types.InAssembly(assembly).That().HaveDependencyOn(typeof(AppointmentSystemDbContext).FullName!).GetTypes().ShouldBeEmpty(assembly.GetName().Name);
    }

    [Fact]
    public void Given_InfrastructureTypes_When_LookingForTheProfessionalState_Then_OnlyTheRepositoryAndTheModelUseIt()
    {
        // La table transverse (hors RLS) n'est jamais exposée telle quelle : ni contrôleur ni réponse ne la référencent.
        Types.InAssembly(typeof(global::Program).Assembly).That().HaveDependencyOn(typeof(Healthy.Appointment.Domain.Agenda.ProfessionalState).FullName!).GetTypes().ShouldBeEmpty();
        Types.InAssembly(typeof(global::Healthy.Appointment.Application.DependencyInjection).Assembly).That().HaveDependencyOn(typeof(Healthy.Appointment.Domain.Agenda.ProfessionalState).FullName!).GetTypes()
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToList()
            .ShouldAllBe(name => name.Contains("Slots", StringComparison.Ordinal) || name.Contains("AvailabilityRule", StringComparison.Ordinal) || name.Contains("Professional", StringComparison.Ordinal) || name.Contains("Checker", StringComparison.Ordinal) || name.Contains("Access", StringComparison.Ordinal) || name.Contains("Agenda", StringComparison.Ordinal)
                || name.Contains("NextAvailability", StringComparison.Ordinal)
                || name.Contains("Planner", StringComparison.Ordinal) // BookingPlanner (itération 16) lit la suspension du praticien
                || name == "PaymentSucceededIntegrationEventHandler"); // itération 17 : un créneau n'est pas repris pour un praticien suspendu (D9)
    }
}
