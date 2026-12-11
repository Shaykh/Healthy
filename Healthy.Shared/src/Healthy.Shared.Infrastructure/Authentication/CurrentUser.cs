using System.Security.Claims;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Http;

namespace Healthy.Shared.Infrastructure.Authentication;

/// <summary>
/// Implémentation de <see cref="ICurrentUser"/> : lit les claims de l'utilisateur de la requête HTTP en cours ; hors requête (message consommé,
/// tâche planifiée), l'utilisateur est anonyme. L'établissement actif vient de <see cref="IEstablishmentContext"/>.
/// </summary>
/// <param name="httpContextAccessor">Accès à la requête en cours.</param>
/// <param name="establishmentContext">Contexte d'établissement du traitement.</param>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor, IEstablishmentContext establishmentContext) : ICurrentUser
{
    /// <summary>Type du claim <c>platform_roles</c>.</summary>
    public const string PlatformRolesClaimType = "platform_roles";

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public string? Subject => Principal?.FindFirst("sub")?.Value ?? Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    /// <inheritdoc />
    public string? Email => Principal?.FindFirst("email")?.Value ?? Principal?.FindFirst(ClaimTypes.Email)?.Value;

    /// <inheritdoc />
    public Guid? PatientId => Principal is null ? null : EstablishmentClaims.GetPatientId(Principal);

    /// <inheritdoc />
    public Guid? ProfessionalId => Principal is null ? null : EstablishmentClaims.GetProfessionalId(Principal);

    /// <inheritdoc />
    public IReadOnlySet<string> RealmRoles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>();

    /// <inheritdoc />
    public IReadOnlySet<string> PlatformRoles =>
        Principal?.FindAll(PlatformRolesClaimType).Select(c => c.Value).Where(Roles.PlatformRoles.Contains).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>();

    /// <inheritdoc />
    public IReadOnlySet<string> ActiveEstablishmentRoles =>
        Principal is not null && establishmentContext.EstablishmentId is { } establishmentId
            ? EstablishmentClaims.GetRoles(Principal, establishmentId)
            : new HashSet<string>();
}
