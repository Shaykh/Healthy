using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// Course concurrente sur l'enregistrement d'une notification (itération 02, D8 et D9) : plusieurs insertions simultanées pour le même
/// événement source (même <c>SourceEventId</c>, même cible, même type), chacune dans sa propre portée (son propre DbContext), contre un
/// vrai PostgreSQL. Une seule ligne doit exister, aucune exception ne doit sortir du repository, et chaque perdant reçoit <c>Duplicate</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationConcurrencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const int Rounds = 3;
    private const int ConcurrentInsertions = 8;

    [Fact]
    public async Task Given_ConcurrentInsertionsForSameSourceEvent_When_Adding_Then_SingleRowNoExceptionAndLosersGetDuplicate()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);

        for (var round = 0; round < Rounds; round++)
        {
            var sourceEventId = Guid.NewGuid();
            var patientId = Guid.NewGuid();
            using var start = new ManualResetEventSlim(false);

            var tasks = Enumerable.Range(0, ConcurrentInsertions).Select(_ => Task.Run(() => scenario.WithScopeAsync(async services =>
            {
                var notification = NotificationEntity.Create(
                    patientId, "Patient", "Appointment completed", "Body", "AppointmentCompleted", "Appointment", Guid.NewGuid(),
                    sourceEventId: sourceEventId);
                start.Wait();
                return await services.GetRequiredService<INotificationRepository>().AddAsync(notification);
            }))).ToArray();
            start.Set();
            var results = await Task.WhenAll(tasks); // Task.WhenAll relance toute exception : aucune ne doit sortir.

            results.Count(r => r.IsSuccess).ShouldBe(1, "exactly one insertion wins the race");
            results.Where(r => r.IsFailure).ShouldAllBe(
                r => r.Error.Category == ErrorCategory.Duplicate,
                "every loser must receive Duplicate, never a Conflict, an Internal error or an exception");

            var rows = await scenario.WithDbAsync(db =>
                db.Notifications.IgnoreQueryFilters().CountAsync(n => n.SourceEventId == sourceEventId));
            rows.ShouldBe(1, "the unique index on (SourceEventId, TargetId, Type) must leave a single row");
        }
    }
}
