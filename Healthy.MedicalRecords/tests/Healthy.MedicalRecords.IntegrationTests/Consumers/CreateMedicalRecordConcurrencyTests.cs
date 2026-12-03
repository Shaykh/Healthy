using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.MedicalRecords.IntegrationTests.Consumers;

/// <summary>
/// Course concurrente sur la création du dossier « Registration » (itération 02, tâche 6, D8 et D9) : plusieurs créations simultanées
/// pour le même patient, chacune dans sa propre portée, contre un vrai PostgreSQL. Un seul dossier doit exister, aucune exception ne doit
/// sortir de la commande, et chaque perdant reçoit <c>Duplicate</c>. Rouge tant que l'index unique
/// <c>IX_MedicalRecords_PatientId_Registration_Unique</c> n'existe pas (tâche 8).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class CreateMedicalRecordConcurrencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const int ConcurrentCreations = 8;

    [Fact]
    public async Task Given_ConcurrentRegistrationsForSamePatient_When_Creating_Then_SingleRecordNoExceptionAndLosersGetDuplicate()
    {
        await using var scenario = await MedicalRecordsScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        var command = new CreateMedicalRecordCommand(
            patientId, "Registration", "Patient registered", "Patient registered in the system.", DateTime.UtcNow);
        using var start = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, ConcurrentCreations).Select(_ => Task.Run(() => scenario.WithScopeAsync(async services =>
        {
            start.Wait();
            return await services.GetRequiredService<ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>>()
                .HandleAsync(command, CancellationToken.None);
        }))).ToArray();
        start.Set();
        var results = await Task.WhenAll(tasks); // Task.WhenAll relance toute exception : aucune ne doit sortir.

        var records = await scenario.WithDbAsync(db =>
            db.MedicalRecords.IgnoreQueryFilters().CountAsync(r => r.PatientId == patientId && r.RecordType == "Registration"));
        records.ShouldBe(1, "the unique index on (PatientId) for Registration records must leave a single row");
        results.Count(r => r.IsSuccess).ShouldBe(1, "exactly one creation wins the race");
        results.Where(r => r.IsFailure).ShouldAllBe(r => r.Error.Category == ErrorCategory.Duplicate, "every loser must receive Duplicate");
    }
}
