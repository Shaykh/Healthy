using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.Extensions.Configuration;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Outbox;

/// <summary>Construit un <see cref="EfCoreOutboxWriter"/> sans corrélation ni établissement actif, pour les tests qui n'exercent que l'écriture d'une ligne.</summary>
internal static class OutboxWriterTestSupport
{
    /// <summary>Crée l'écrivain avec une corrélation absente et aucun établissement actif.</summary>
    public static EfCoreOutboxWriter CreateWriter(IHasOutbox context, IConfiguration configuration) =>
        new(context, configuration, new NoCorrelation(), new NoEstablishment());

    private sealed class NoCorrelation : ICorrelationIdAccessor
    {
        public string? GetCorrelationId() => null;
    }

    private sealed class NoEstablishment : IEstablishmentContext
    {
        public Guid? EstablishmentId => null;
        public Guid? PatientId => null;
    }
}
