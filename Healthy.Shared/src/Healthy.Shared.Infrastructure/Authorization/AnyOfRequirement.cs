using Healthy.Shared.Application.Establishments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Exigence composée « l'une au moins des alternatives » (D8, sécurité § 5 : POL-150, 151, 152 et 161, politiques mixtes patient ou établissement).
/// Les alternatives sont des exigences de rôle de realm (<see cref="RolesAuthorizationRequirement"/>) ou de rôle d'établissement (<see cref="EstablishmentRoleRequirement"/>).
/// </summary>
public sealed class AnyOfRequirement : IAuthorizationRequirement
{
    /// <summary>Crée l'exigence.</summary>
    /// <param name="alternatives">Alternatives (au moins deux) ; seuls les rôles de realm et les rôles d'établissement sont pris en charge.</param>
    /// <exception cref="ArgumentException">Moins de deux alternatives, ou une alternative d'un type non pris en charge.</exception>
    public AnyOfRequirement(params IAuthorizationRequirement[] alternatives)
    {
        if (alternatives.Length < 2)
            throw new ArgumentException("At least two alternatives are required.", nameof(alternatives));
        if (alternatives.Any(a => a is not (RolesAuthorizationRequirement or EstablishmentRoleRequirement)))
            throw new ArgumentException("Only realm role and establishment role requirements are supported.", nameof(alternatives));

        Alternatives = alternatives;
    }

    /// <summary>Alternatives composées.</summary>
    public IReadOnlyList<IAuthorizationRequirement> Alternatives { get; }
}

/// <summary>Évalue <see cref="AnyOfRequirement"/> : succès dès qu'une alternative est satisfaite.</summary>
/// <param name="establishmentContext">Contexte d'établissement de la requête.</param>
public sealed class AnyOfHandler(IEstablishmentContext establishmentContext) : AuthorizationHandler<AnyOfRequirement>
{
    /// <inheritdoc />
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AnyOfRequirement requirement)
    {
        var user = context.User;
        var satisfied = requirement.Alternatives.Any(alternative => alternative switch
        {
            RolesAuthorizationRequirement realm => user.Identity?.IsAuthenticated == true && realm.AllowedRoles.Any(user.IsInRole),
            EstablishmentRoleRequirement establishment => establishment.IsSatisfiedBy(user, establishmentContext.EstablishmentId),
            _ => false
        });

        if (satisfied)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
