using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Authorization;

namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Exigence « rôle détenu dans l'établissement actif » (D8, sécurité § 5) : l'utilisateur doit détenir l'un des <see cref="Roles"/> dans l'établissement
/// désigné par <c>X-Establishment-Id</c>, d'après le claim <c>establishments</c>. Un rôle détenu dans un autre établissement, ou sans établissement actif, est refusé.
/// </summary>
/// <param name="roles">Rôles d'établissement acceptés (au moins un).</param>
public sealed class EstablishmentRoleRequirement(params string[] roles) : IAuthorizationRequirement
{
    /// <summary>Rôles d'établissement acceptés.</summary>
    public IReadOnlyList<string> Roles { get; } = roles.Length > 0
        ? roles
        : throw new ArgumentException("At least one establishment role is required.", nameof(roles));

    /// <summary>Indique si <paramref name="user"/> détient l'un des rôles dans l'établissement <paramref name="activeEstablishmentId"/>.</summary>
    internal bool IsSatisfiedBy(System.Security.Claims.ClaimsPrincipal user, Guid? activeEstablishmentId) =>
        user.Identity?.IsAuthenticated == true
        && activeEstablishmentId is { } establishmentId
        && EstablishmentClaims.GetRoles(user, establishmentId).Overlaps(Roles);
}

/// <summary>Évalue <see cref="EstablishmentRoleRequirement"/> avec l'établissement actif de <see cref="IEstablishmentContext"/>.</summary>
/// <param name="establishmentContext">Contexte d'établissement de la requête.</param>
public sealed class EstablishmentRoleHandler(IEstablishmentContext establishmentContext) : AuthorizationHandler<EstablishmentRoleRequirement>
{
    /// <inheritdoc />
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, EstablishmentRoleRequirement requirement)
    {
        if (requirement.IsSatisfiedBy(context.User, establishmentContext.EstablishmentId))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
