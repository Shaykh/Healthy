using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>Droits sur l'agenda d'un praticien (D7, POL-154, condition <c>own-agenda</c>) dans l'établissement actif.</summary>
public interface IAgendaAccess
{
    /// <summary>
    /// Vérifie que l'utilisateur peut gérer l'agenda du praticien : <c>404</c> <c>appointment.professional_not_found</c> si le praticien n'est pas membre actif (rôle praticien)
    /// de l'établissement actif ; sinon succès pour <c>establishment_admin</c> et <c>secretary</c>, ou pour un <c>practitioner</c> sur lui-même ; sinon <c>403</c> <c>appointment.agenda_not_allowed</c>.
    /// </summary>
    Task<Result> EnsureCanManageAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Résout le praticien visé d'une lecture : <paramref name="requested"/> s'il est donné (droits vérifiés par <see cref="EnsureCanManageAsync"/>) ; sinon le praticien connecté
    /// (<c>practitioner</c>) ou <see langword="null"/> pour tous les praticiens de l'établissement (<c>secretary</c>, <c>establishment_admin</c>).
    /// </summary>
    Task<Result<Guid?>> ResolveScopeAsync(Guid? requested, CancellationToken cancellationToken = default);

    /// <summary>
    /// Résout les praticiens visés par une <b>lecture</b> d'agenda (POL-153, D7). <c>secretary</c>, <c>reception</c> et <c>establishment_admin</c> : ceux demandés (chacun doit être praticien
    /// actif de l'établissement, sinon <c>404</c>) ou, sans demande, tous (<see langword="null"/>). <c>practitioner</c> et <c>replacement</c> : leur propre agenda seulement, sans période de
    /// remplacement au MVP (un confrère de l'établissement : <c>403</c> <c>appointment.agenda_not_allowed</c>, un praticien étranger à l'établissement : <c>404</c>).
    /// </summary>
    Task<Result<IReadOnlyCollection<Guid>?>> ResolveReadScopeAsync(IReadOnlyCollection<Guid>? requested, CancellationToken cancellationToken = default);
}
