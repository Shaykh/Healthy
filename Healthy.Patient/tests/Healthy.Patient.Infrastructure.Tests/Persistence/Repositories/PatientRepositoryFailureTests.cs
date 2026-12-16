using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Tests.Persistence.Repositories;

/// <summary>
/// Chaque opération de <c>PatientRepository</c> convertit une défaillance de la persistance en erreur <c>Internal</c> au lieu de lever une exception.
/// La défaillance est simulée par un contexte déjà libéré.
/// </summary>
public sealed class PatientRepositoryFailureTests
{
    private static PatientRepository CreateRepositoryOnDisposedContext()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var context = new PatientDbContext(options);
        context.Dispose();
        return new PatientRepository(context);
    }

    private static PatientAggregate CreatePatient()
    {
        var result = PatientAggregate.Create("Jane", "Doe", new DateOnly(1990, 5, 15), "PAT-2025-00001", null, null);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private static void ShouldBeInternal(Result result, string messageStart)
    {
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(Error.Internal("x").Code);
        result.Error.Message.ShouldStartWith(messageStart);
    }

    [Fact]
    public async Task Given_FailingContext_When_GettingById_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().GetByIdAsync(Guid.NewGuid());

        ShouldBeInternal(result, "Error retrieving patient");
    }

    [Fact]
    public async Task Given_FailingContext_When_GettingByPatientNumber_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().GetByPatientNumberAsync("PAT-2025-00001");

        ShouldBeInternal(result, "Error retrieving patient");
    }

    [Fact]
    public async Task Given_FailingContext_When_ListingPatients_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().GetAsync("doe");

        ShouldBeInternal(result, "Error retrieving patients");
    }

    [Fact]
    public async Task Given_FailingContext_When_CountingPatients_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().GetTotalCountAsync("doe");

        ShouldBeInternal(result, "Error counting patients");
    }

    [Fact]
    public async Task Given_FailingContext_When_GettingNextPatientNumber_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().GetNextPatientNumberInYearAsync(2025);

        ShouldBeInternal(result, "Error getting next patient number");
    }

    [Fact]
    public async Task Given_FailingContext_When_AddingPatient_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().AddAsync(CreatePatient());

        ShouldBeInternal(result, "Error adding patient");
    }

    [Fact]
    public async Task Given_FailingContext_When_UpdatingPatient_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().UpdateAsync(CreatePatient());

        ShouldBeInternal(result, "Error updating patient");
    }

    [Fact]
    public async Task Given_FailingContext_When_DeletingPatient_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().DeleteAsync(CreatePatient());

        ShouldBeInternal(result, "Error deleting patient");
    }

    [Fact]
    public async Task Given_FailingContext_When_CheckingPatientNumber_Then_ReturnsInternalError()
    {
        var result = await CreateRepositoryOnDisposedContext().ExistsByPatientNumberAsync("PAT-2025-00001", Guid.NewGuid());

        ShouldBeInternal(result, "Error checking patient number");
    }
}
