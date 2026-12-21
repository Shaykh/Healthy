using Healthy.Compliance.Domain.Entities;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Repositories;

/// <summary>Accès en ajout seul au journal d'audit des actions administratives.</summary>
public interface IAdminAuditRepository
{
    /// <summary>
    /// Ajoute une ligne et la valide aussitôt (le journal ne passe pas par une transaction métier : l'événement reçu ou la lecture est l'unité de travail).
    /// Renvoie une erreur <c>Duplicate</c> si une ligne existe déjà pour le même événement d'origine (livraison en double).
    /// </summary>
    Task<Result> AppendAsync(AdminAuditEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une ligne au contexte sans la valider : elle l'est avec la transaction métier de l'appelant (import du catalogue CMU, une même transaction que la version et l'outbox).</summary>
    void Stage(AdminAuditEntry entry);
}
