using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>
/// Implémentation de <see cref="IAgendaAccess"/> (D7) : rôles de l'établissement actif lus dans <see cref="ICurrentUser"/>, appartenance du praticien lue dans la projection locale.
/// Les rôles d'établissement sont ceux de la sécurité § 2.2 (les constantes de <c>Roles</c> sont dans Shared.Infrastructure, que la couche Application ne référence pas).
/// </summary>
public sealed class AgendaAccess(IEstablishmentContext context, ICurrentUser user, IAgendaRepository repository) : IAgendaAccess
{
    private const string EstablishmentAdminRole = "establishment_admin";
    private const string SecretaryRole = "secretary";
    private const string PractitionerRole = "practitioner";

    /// <inheritdoc />
    public async Task<Result> EnsureCanManageAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        if (context.EstablishmentId is null)
            return Result.Failure(AgendaErrors.ProfessionalNotFound(professionalId));

        var memberships = await repository.ListMembershipsAsync(professionalId, cancellationToken);
        if (!memberships.Any(m => m.IsActivePractitioner))
            return Result.Failure(AgendaErrors.ProfessionalNotFound(professionalId));

        var roles = user.ActiveEstablishmentRoles;
        if (roles.Contains(EstablishmentAdminRole) || roles.Contains(SecretaryRole))
            return Result.Success();

        return roles.Contains(PractitionerRole) && user.ProfessionalId is { } own && own == professionalId
            ? Result.Success()
            : Result.Failure(AgendaErrors.AgendaNotAllowed());
    }

    /// <inheritdoc />
    public async Task<Result<Guid?>> ResolveScopeAsync(Guid? requested, CancellationToken cancellationToken = default)
    {
        var roles = user.ActiveEstablishmentRoles;
        Guid? target = requested;
        if (target is null)
        {
            if (roles.Contains(EstablishmentAdminRole) || roles.Contains(SecretaryRole))
                return context.EstablishmentId is null ? Result.Failure<Guid?>(AccessGuardErrors.OutOfScope) : Result.Success<Guid?>(null);

            if (roles.Contains(PractitionerRole) && user.ProfessionalId is { } own)
                target = own;
            else
                return Result.Failure<Guid?>(AgendaErrors.AgendaNotAllowed());
        }

        var allowed = await EnsureCanManageAsync(target.Value, cancellationToken);
        return allowed.IsFailure ? Result.Failure<Guid?>(allowed.Error) : Result.Success<Guid?>(target);
    }
}
