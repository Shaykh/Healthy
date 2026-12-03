using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Consumers;

/// <summary>
/// Course concurrente sur la création de facture (itération 02, tâche 6, D8 et D9) : plusieurs créations simultanées pour le même
/// rendez-vous, chacune dans sa propre portée (son propre DbContext), contre un vrai PostgreSQL. Une seule ligne doit exister,
/// aucune exception ne doit sortir de la commande, et chaque perdant reçoit <c>Duplicate</c> (jamais une <c>DbUpdateException</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class CreateInvoiceConcurrencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const int Rounds = 3;
    private const int ConcurrentCreations = 8;

    [Fact]
    public async Task Given_ConcurrentCreationsForSameAppointment_When_Creating_Then_SingleInvoiceNoExceptionAndLosersGetDuplicate()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);

        for (var round = 0; round < Rounds; round++)
        {
            var appointmentId = Guid.NewGuid();
            var command = new CreateInvoiceCommand(
                Guid.NewGuid(), InvoiceStatus.Draft, 0m, "USD", null, null, "Appointment completed", appointmentId);
            using var start = new ManualResetEventSlim(false);

            var tasks = Enumerable.Range(0, ConcurrentCreations).Select(_ => Task.Run(() => scenario.WithScopeAsync(async services =>
            {
                start.Wait();
                return await services.GetRequiredService<ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>>()
                    .HandleAsync(command, CancellationToken.None);
            }))).ToArray();
            start.Set();
            var results = await Task.WhenAll(tasks); // Task.WhenAll relance toute exception : aucune ne doit sortir.

            results.Count(r => r.IsSuccess).ShouldBe(1, "exactly one creation wins the race");
            results.Where(r => r.IsFailure).ShouldAllBe(
                r => r.Error.Category == ErrorCategory.Duplicate,
                "every loser must receive Duplicate, never a Conflict or an exception");

            var invoices = await scenario.WithDbAsync(db =>
                db.Invoices.IgnoreQueryFilters().CountAsync(i => i.AppointmentId == appointmentId));
            invoices.ShouldBe(1, "the unique index on the appointment must leave a single row");
        }
    }
}
