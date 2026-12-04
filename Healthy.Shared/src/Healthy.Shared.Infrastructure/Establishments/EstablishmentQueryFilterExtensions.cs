using System.Linq.Expressions;
using System.Reflection;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>Filtre global EF Core de l'isolation par établissement (D11), aligné sur la politique RLS.</summary>
public static class EstablishmentQueryFilterExtensions
{
    /// <summary>
    /// Pose, sur chaque entité racine <see cref="IEstablishmentScoped"/> et/ou <see cref="IPatientScoped"/> du modèle, un filtre global unique :
    /// établissement actif égal à <c>EstablishmentId</c> <b>ou</b> patient actif égal à <c>PatientId</c> (chaque terme est faux quand la valeur du contexte
    /// est absente) ; la partie correspondante seule pour une entité qui n'implémente qu'un des deux marqueurs. EF Core ne garde qu'un filtre anonyme par entité.
    /// </summary>
    /// <remarks>
    /// À appeler dans <c>OnModelCreating</c> avec <c>this</c>. Le modèle étant construit une fois par type de contexte puis mis en cache, les valeurs
    /// sont lues sur <b>l'instance du <typeparamref name="TContext"/></b> (constante typée <typeparamref name="TContext"/>, que EF remplace par le contexte courant
    /// à chaque requête) et non sur un objet extérieur. Les entités possédées et dérivées héritent du filtre de leur racine.
    /// </remarks>
    /// <typeparam name="TContext">Type concret du <c>DbContext</c>, qui expose l'établissement et le patient actifs.</typeparam>
    /// <param name="modelBuilder">Constructeur du modèle.</param>
    /// <param name="context">Instance du contexte en cours de construction (<c>this</c>).</param>
    public static ModelBuilder ApplyEstablishmentQueryFilters<TContext>(this ModelBuilder modelBuilder, TContext context)
        where TContext : DbContext, IEstablishmentFilterSource
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ArgumentNullException.ThrowIfNull(context);

        var rootTypes = modelBuilder.Model.GetEntityTypes()
            .Where(type => type.BaseType is null && !type.IsOwned())
            .ToList();

        foreach (var entityType in rootTypes)
        {
            var filter = BuildFilter(entityType.ClrType, context);
            if (filter is not null)
                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }

        return modelBuilder;
    }

    private static LambdaExpression? BuildFilter<TContext>(Type entityClrType, TContext context)
        where TContext : DbContext, IEstablishmentFilterSource
    {
        var establishmentScoped = typeof(IEstablishmentScoped).IsAssignableFrom(entityClrType);
        var patientScoped = typeof(IPatientScoped).IsAssignableFrom(entityClrType);
        if (!establishmentScoped && !patientScoped)
            return null;

        var entity = Expression.Parameter(entityClrType, "e");
        var contextConstant = Expression.Constant(context, typeof(TContext));

        Expression? body = null;
        if (establishmentScoped)
        {
            body = Matches(
                contextConstant,
                typeof(IEstablishmentFilterSource).GetProperty(nameof(IEstablishmentFilterSource.CurrentEstablishmentId))!,
                entity,
                typeof(IEstablishmentScoped).GetProperty(nameof(IEstablishmentScoped.EstablishmentId))!);
        }

        if (patientScoped)
        {
            var patientMatch = Matches(
                contextConstant,
                typeof(IEstablishmentFilterSource).GetProperty(nameof(IEstablishmentFilterSource.CurrentPatientId))!,
                entity,
                typeof(IPatientScoped).GetProperty(nameof(IPatientScoped.PatientId))!);
            body = body is null ? patientMatch : Expression.OrElse(body, patientMatch);
        }

        return Expression.Lambda(body!, entity);
    }

    /// <summary><c>context.Current… == (Guid?)e.…</c> : faux quand la valeur du contexte est absente (l'identifiant de l'entité n'est jamais nul).</summary>
    private static BinaryExpression Matches(Expression contextConstant, PropertyInfo contextProperty, ParameterExpression entity, PropertyInfo markerProperty)
    {
        var entityProperty = entity.Type.GetProperty(markerProperty.Name, BindingFlags.Public | BindingFlags.Instance);
        Expression entityValue = entityProperty is not null
            ? Expression.Property(entity, entityProperty)
            : Expression.Property(Expression.Convert(entity, markerProperty.DeclaringType!), markerProperty);

        return Expression.Equal(
            Expression.Property(contextConstant, contextProperty),
            Expression.Convert(entityValue, typeof(Guid?)));
    }
}
