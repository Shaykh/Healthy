using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Moq;

namespace Healthy.Staff.Application.Tests.Platform;

/// <summary>Doublures communes aux tests des handlers de la plateforme (itération 12) : dépôts, garde d'accès, utilisateur, contexte, outbox et unité de travail.</summary>
internal sealed class PlatformFakes
{
    public static readonly DateTime Now = new(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
    public static readonly Guid Establishment = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Mock<IProfessionalRepository> Professionals { get; } = new();
    public Mock<IMembershipRepository> Memberships { get; } = new();
    public Mock<IActRepository> Acts { get; } = new();
    public Mock<IAccessGuard> Guard { get; } = new();
    public Mock<ICurrentUser> User { get; } = new();
    public Mock<IEstablishmentContext> Context { get; } = new();
    public Mock<IEstablishmentContextAccessor> ContextAccessor { get; } = new();
    public Mock<IUnitOfWork> UnitOfWork { get; } = new();
    public Mock<IInvitationLinkBuilder> Links { get; } = new();
    public List<(string RoutingKey, object Event)> Enqueued { get; } = [];
    public List<Guid?> ContextsUsed { get; } = [];
    public RecordingOutbox Outbox { get; }
    public TimeProvider Time { get; } = new FixedTimeProvider(Now);

    public PlatformFakes()
    {
        Outbox = new RecordingOutbox(Enqueued);
        Guard.Setup(g => g.IsActiveEstablishment(It.IsAny<Guid>())).Returns(Result.Success());
        Guard.Setup(g => g.IsOwnAgenda(It.IsAny<Guid>())).Returns(Result.Success());
        Context.SetupGet(c => c.EstablishmentId).Returns(Establishment);
        User.SetupGet(u => u.IsAuthenticated).Returns(true);
        User.SetupGet(u => u.Subject).Returns("kc-user-1");
        User.SetupGet(u => u.Email).Returns("dr.kouassi@example.org");
        User.SetupGet(u => u.PlatformRoles).Returns(new HashSet<string> { "verifier" });
        Professionals.Setup(p => p.GetDocumentsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Professionals.Setup(p => p.GetDocumentsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Professionals.Setup(p => p.FindByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Professionals.Setup(p => p.GetReferentialsAsync(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Memberships.Setup(m => m.FindOpenByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Memberships.Setup(m => m.GetLinksAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Memberships.Setup(m => m.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Acts.Setup(a => a.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Links.Setup(l => l.Build(It.IsAny<string>())).Returns((string token) => $"https://pro.example.org/invitation/{token}");
        ContextAccessor
            .Setup(c => c.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>()))
            .Returns((Guid? id, Guid? _) =>
            {
                ContextsUsed.Add(id);
                return Mock.Of<IDisposable>();
            });
    }

    public static Professional DraftProfessional(string profession = "medecin", string keycloakUserId = "kc-user-1")
    {
        var professional = Professional.CreateShell(keycloakUserId, "dr.kouassi@example.org");
        professional.UpdateProfile("Aya", "Kouassi", null, profession, ["cardiologie"], "CI-1234", null, null, Now);
        return professional;
    }

    public static Professional PendingProfessional()
    {
        var professional = DraftProfessional();
        professional.Submit([DocumentKinds.Diploma, DocumentKinds.OrderRegistration, DocumentKinds.Identity], true, Now);
        return professional;
    }

    public static Professional VerifiedProfessional()
    {
        var professional = PendingProfessional();
        professional.Verify("kc-verifier", Now);
        return professional;
    }

    public static IEnumerable<T> Events<T>(IEnumerable<(string RoutingKey, object Event)> enqueued, string routingKey) =>
        enqueued.Where(e => e.RoutingKey == routingKey).Select(e => (T)e.Event);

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
