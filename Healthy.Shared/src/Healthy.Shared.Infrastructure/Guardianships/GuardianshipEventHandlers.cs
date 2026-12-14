using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>Consommateur de <c>patient.dependent-added</c> : alimente la projection <c>guardianships</c> (D5).</summary>
public sealed class DependentAddedGuardianshipHandler<TContext>(GuardianshipProjection<TContext> projection)
    : IIntegrationEventHandler<DependentAddedIntegrationEvent> where TContext : DbContext, IGuardianshipsDbContext
{
    /// <inheritdoc />
    public Task HandleAsync(DependentAddedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent, cancellationToken);
}

/// <summary>Consommateur de <c>patient.dependent-guardian-added</c> : alimente la projection <c>guardianships</c> (D5).</summary>
public sealed class DependentGuardianAddedGuardianshipHandler<TContext>(GuardianshipProjection<TContext> projection)
    : IIntegrationEventHandler<DependentGuardianAddedIntegrationEvent> where TContext : DbContext, IGuardianshipsDbContext
{
    /// <inheritdoc />
    public Task HandleAsync(DependentGuardianAddedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent, cancellationToken);
}

/// <summary>Consommateur de <c>patient.dependent-updated</c> : alimente la projection <c>guardianships</c> (D5).</summary>
public sealed class DependentUpdatedGuardianshipHandler<TContext>(GuardianshipProjection<TContext> projection)
    : IIntegrationEventHandler<DependentUpdatedIntegrationEvent> where TContext : DbContext, IGuardianshipsDbContext
{
    /// <inheritdoc />
    public Task HandleAsync(DependentUpdatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent, cancellationToken);
}

/// <summary>Consommateur de <c>patient.dependent-removed</c> : alimente la projection <c>guardianships</c> (D5).</summary>
public sealed class DependentRemovedGuardianshipHandler<TContext>(GuardianshipProjection<TContext> projection)
    : IIntegrationEventHandler<DependentRemovedIntegrationEvent> where TContext : DbContext, IGuardianshipsDbContext
{
    /// <inheritdoc />
    public Task HandleAsync(DependentRemovedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        projection.ApplyAsync(integrationEvent, cancellationToken);
}
