using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.IntegrationTests.Infrastructure;

/// <summary>
/// Requêtes de <see cref="AppointmentRepository"/> sur PostgreSQL réel (détection de chevauchement et numérotation annuelle ; itération 03, tâche 6, étape 7, décision D9 étendue).
/// Le fournisseur InMemory évalue le filtre côté client et ne détecte pas une expression non traduisible par EF Core :
/// ces tests exercent donc la vraie traduction SQL (propriété <c>Status</c> convertie en chaîne, objets valeur détenus).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AppointmentRepositoryPostgreSqlTests(PostgreSqlFixture postgres)
{
    private static readonly DateTime Start = DateTime.UtcNow.Date.AddDays(10).AddHours(9);

    private async Task<AppointmentDbContext> NewContextAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync("appointment_repo_it");
        await PostgreSqlFixture.MigrateAsync<AppointmentDbContext>(connectionString, o => new AppointmentDbContext(o));
        return new AppointmentDbContext(new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql(connectionString).Options);
    }

    private static async Task<AppointmentAggregate> AddAsync(AppointmentDbContext context, Guid staffId, string status, int number)
    {
        var created = await AppointmentAggregate.CreateAsync(
            PatientId.CreateNew(),
            StaffId.Create(staffId).Value,
            AppointmentTime.Create(Start, Start.AddMinutes(30)).Value,
            AppointmentAggregate.GenerateCode("DOC", number, Start));
        var appointment = created.Value;

        switch (status)
        {
            case "Confirmed":
                appointment.Confirm().IsSuccess.ShouldBeTrue();
                break;
            case "Cancelled":
                appointment.Cancel("Test").IsSuccess.ShouldBeTrue();
                break;
            case "NoShow":
                appointment.Confirm().IsSuccess.ShouldBeTrue();
                appointment.MarkAsNoShow().IsSuccess.ShouldBeTrue();
                break;
        }

        context.Appointments.Add(appointment);
        await context.SaveChangesAsync();
        return appointment;
    }

    private static AppointmentTime Slot(int offsetMinutes, int durationMinutes = 30)
        => AppointmentTime.Create(Start.AddMinutes(offsetMinutes), Start.AddMinutes(offsetMinutes + durationMinutes)).Value;

    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Confirmed")]
    public async Task Given_ActiveAppointmentOnSameSlot_When_CheckingOverlap_Then_ReturnsTrue(string status)
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        await AddAsync(context, staffId, status, 1);

        var result = await new AppointmentRepository(context)
            .HasOverlappingAppointmentAsync(StaffId.Create(staffId).Value, Slot(10));

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Cancelled")]
    [InlineData("NoShow")]
    public async Task Given_CancelledOrNoShowAppointmentOnSameSlot_When_CheckingOverlap_Then_ReturnsFalse(string status)
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        await AddAsync(context, staffId, status, 1);

        var result = await new AppointmentRepository(context)
            .HasOverlappingAppointmentAsync(StaffId.Create(staffId).Value, Slot(10));

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBeFalse();
    }

    /// <summary>
    /// Numérotation annuelle : les bornes de l'année doivent être en UTC, Npgsql refusant un <c>DateTime</c> de nature <c>Unspecified</c> pour un <c>timestamptz</c>
    /// (la création par l'API répondait 500 : « Cannot write DateTime with Kind=Unspecified »).
    /// </summary>
    [Fact]
    public async Task Given_ExistingAppointmentInYear_When_AddingWithCodeGeneration_Then_CodeNumberIsNextInYear()
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        await AddAsync(context, staffId, "Scheduled", 1);
        var repository = new AppointmentRepository(context);
        var second = (await AppointmentAggregate.CreateAsync(
            PatientId.CreateNew(),
            StaffId.Create(staffId).Value,
            AppointmentTime.Create(Start.AddHours(2), Start.AddHours(3)).Value,
            AppointmentAggregate.GenerateCode("DOC", 0, Start))).Value;

        var result = await repository.AddWithCodeGenerationAsync(second, "DOC", Start);

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.Code.ShouldBe(AppointmentAggregate.GenerateCode("DOC", 2, Start));
    }

    [Fact]
    public async Task Given_AppointmentsInYear_When_CountingByStaffAndYear_Then_ReturnsCount()
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        await AddAsync(context, staffId, "Scheduled", 1);

        var result = await new AppointmentRepository(context)
            .GetAppointmentCountByStaffAndYearAsync(StaffId.Create(staffId).Value, Start.Year);

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AppointmentOfAnotherStaff_When_CheckingOverlap_Then_ReturnsFalse()
    {
        await using var context = await NewContextAsync();
        await AddAsync(context, Guid.NewGuid(), "Scheduled", 1);

        var result = await new AppointmentRepository(context)
            .HasOverlappingAppointmentAsync(StaffId.CreateNew(), Slot(10));

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AdjacentSlot_When_CheckingOverlap_Then_ReturnsFalse()
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        await AddAsync(context, staffId, "Scheduled", 1);

        var result = await new AppointmentRepository(context)
            .HasOverlappingAppointmentAsync(StaffId.Create(staffId).Value, Slot(30));

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_OverlappingAppointmentExcludedById_When_CheckingOverlap_Then_ReturnsFalse()
    {
        await using var context = await NewContextAsync();
        var staffId = Guid.NewGuid();
        var appointment = await AddAsync(context, staffId, "Scheduled", 1);

        var result = await new AppointmentRepository(context)
            .HasOverlappingAppointmentAsync(StaffId.Create(staffId).Value, Slot(10), appointment.Id);

        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : null);
        result.Value.ShouldBeFalse();
    }
}
