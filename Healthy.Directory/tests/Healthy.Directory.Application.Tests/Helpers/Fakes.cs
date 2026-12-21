using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Moq;

namespace Healthy.Directory.Application.Tests.Helpers;

/// <summary>Doublures communes aux tests des handlers : dépôt, garde d'accès, utilisateur, outbox, unité de travail et contexte d'établissement.</summary>
internal sealed class Fakes
{
    public static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    public Mock<IEstablishmentRepository> Repository { get; } = new();
    public Mock<IReferentialRepository> Referentials { get; } = new();
    public Mock<IAccessGuard> Guard { get; } = new();
    public Mock<ICurrentUser> User { get; } = new();
    public RecordingOutbox Outbox { get; }
    public Mock<IUnitOfWork> UnitOfWork { get; } = new();
    public Mock<ISearchProjector> Projector { get; } = new();
    public Mock<IEstablishmentContextAccessor> Context { get; } = new();
    public List<(string RoutingKey, object Event)> Enqueued { get; } = [];
    public List<Guid?> ContextsUsed { get; } = [];
    public TimeProvider Time { get; } = new FixedTimeProvider(Now);

    public Fakes()
    {
        Guard.Setup(g => g.IsActiveEstablishment(It.IsAny<Guid>())).Returns(Result.Success());
        User.SetupGet(u => u.IsAuthenticated).Returns(true);
        User.SetupGet(u => u.Subject).Returns("kc-admin-1");
        User.SetupGet(u => u.PlatformRoles).Returns(new HashSet<string> { "platform_admin" });
        Outbox = new RecordingOutbox(Enqueued);
        Context
            .Setup(c => c.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>()))
            .Returns((Guid? id, Guid? _) =>
            {
                ContextsUsed.Add(id);
                return Mock.Of<IDisposable>();
            });
    }

    public static Establishment Draft() =>
        Establishment.Create("Clinique Sainte-Marie", "clinic", null, null, "kc-user-1").Value;

    public static Establishment Pending()
    {
        var establishment = Draft();
        establishment.Submit(true, true, Now);
        return establishment;
    }

    public static Establishment Verified()
    {
        var establishment = Pending();
        establishment.Verify(Now);
        return establishment;
    }

    /// <summary>Outbox de test : garde les événements mis en file, dans l'ordre.</summary>
    internal sealed class RecordingOutbox(List<(string RoutingKey, object Event)> enqueued) : IOutboxWriter
    {
        public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
            where TEvent : Healthy.Shared.IntegrationEvents.IntegrationEvent
        {
            enqueued.Add((routingKey, integrationEvent));
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
    }
}
