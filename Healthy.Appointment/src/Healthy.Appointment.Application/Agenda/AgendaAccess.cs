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
    private const string ReceptionRole = "reception";
    private const string ReplacementRole = "replacement";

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

    /// <inheritdoc />
    public async Task<Result<IReadOnlyCollection<Guid>?>> ResolveReadScopeAsync(IReadOnlyCollection<Guid>? requested, CancellationToken cancellationToken = default)
    {
        if (context.EstablishmentId is null)
            return Result.Failure<IReadOnlyCollection<Guid>?>(AccessGuardErrors.OutOfScope);

        var roles = user.ActiveEstablishmentRoles;
        var seesEveryone = roles.Contains(EstablishmentAdminRole) || roles.Contains(SecretaryRole) || roles.Contains(ReceptionRole);
        var own = roles.Contains(PractitionerRole) || roles.Contains(ReplacementRole) ? user.ProfessionalId : null;
        if (!seesEveryone && own is null)
            return Result.Failure<IReadOnlyCollection<Guid>?>(AgendaErrors.AgendaNotAllowed());

        if (requested is null || requested.Count == 0)
            return Result.Success<IReadOnlyCollection<Guid>?>(seesEveryone ? null : [own!.Value]);

        var targets = requested.Distinct().ToList();
        foreach (var id in targets)
        {
            // Son propre agenda ne demande pas de vérification d'appartenance (un remplaçant n'a pas le rôle praticien dans la projection) ; tout autre praticien doit
            // être membre actif de l'établissement (sinon 404) avant que les droits ne soient jugés (403).
            if (!seesEveryone && id == own)
                continue;

            if (!(await repository.ListMembershipsAsync(id, cancellationToken)).Any(m => m.IsActivePractitioner))
                return Result.Failure<IReadOnlyCollection<Guid>?>(AgendaErrors.ProfessionalNotFound(id));
            if (!seesEveryone)
                return Result.Failure<IReadOnlyCollection<Guid>?>(AgendaErrors.AgendaNotAllowed());
        }

        return Result.Success<IReadOnlyCollection<Guid>?>(targets);
    }
}
