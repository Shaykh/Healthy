// Types écrits uniquement pour prouver que les règles EstablishmentRules détectent une violation (itération 09, Task 6).
// Cette assembly de tests n'est jamais passée aux règles appliquées aux vrais services.
#pragma warning disable CS9113, CS0414 // Paramètre ou champ non lu : seule la présence de l'appel ou de la propriété compte pour les règles.

using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.ArchitectureTests.Faulty.Establishment
{
    /// <summary>Entité fautive : expose <c>EstablishmentId</c> sans implémenter <see cref="IEstablishmentScoped"/>.</summary>
    public sealed class UnscopedEntity
    {
        public Guid EstablishmentId { get; set; }
    }

    /// <summary>Entité conforme : le marqueur est implémenté.</summary>
    public sealed class ScopedEntity : IEstablishmentScoped
    {
        public Guid EstablishmentId { get; set; }
    }

    /// <summary>Entité qui n'a pas d'<c>EstablishmentId</c> : hors de la règle.</summary>
    public sealed class PlainEntity
    {
        public Guid Id { get; set; }
    }

    /// <summary>Contournements volontaires du filtre global, sous les trois formes que prend l'appel (méthode, asynchrone, lambda).</summary>
    public sealed class FilterBypass
    {
        public IQueryable<T> Direct<T>(IQueryable<T> source) where T : class => source.IgnoreQueryFilters();

        public async Task<int> InAsyncMethod(IQueryable<ScopedEntity> source)
        {
            await Task.Yield();
            return await source.IgnoreQueryFilters().CountAsync();
        }

        public Func<IQueryable<ScopedEntity>, IQueryable<ScopedEntity>> InLambda() => source => source.IgnoreQueryFilters();
    }

    /// <summary>Appelant conforme : n'appelle jamais <c>IgnoreQueryFilters</c>.</summary>
    public sealed class CleanQueries
    {
        public IQueryable<ScopedEntity> Filtered(IQueryable<ScopedEntity> source) => source.Where(e => e.EstablishmentId != Guid.Empty);
    }
}
