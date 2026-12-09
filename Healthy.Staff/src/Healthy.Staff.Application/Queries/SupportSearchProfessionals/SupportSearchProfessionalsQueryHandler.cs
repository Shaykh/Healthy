using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.SupportSearchProfessionals;

/// <summary>
/// Retrouve un compte professionnel par adresse exacte (US-016, D1) : identité, adresse, statut, appartenances et rôles (liens transverses), sans justificatif ni
/// motif de refus. Chaque consultation est journalisée dans la même transaction (<c>support-view</c>, RG-019, D14) : une entrée par compte trouvé ; sans résultat, une
/// entrée de sujet <c>none</c> (l'adresse saisie n'est jamais écrite dans le journal). Une liste vide n'est pas une erreur.
/// </summary>
public sealed class SupportSearchProfessionalsQueryHandler(
    IProfessionalRepository professionals,
    IMembershipRepository memberships,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IQueryHandler<SupportSearchProfessionalsQuery, Result<IReadOnlyList<SupportProfessionalAccountResponse>>>
{
    public async Task<Result<IReadOnlyList<SupportProfessionalAccountResponse>>> HandleAsync(SupportSearchProfessionalsQuery query, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var found = await professionals.FindByEmailAsync(Professional.NormaliseEmail(query.Email), cancellationToken);

        var accounts = new List<SupportProfessionalAccountResponse>();
        foreach (var professional in found)
        {
            var links = await memberships.GetLinksAsync(professional.Id, cancellationToken);
            accounts.Add(new SupportProfessionalAccountResponse(
                professional.Id,
                professional.FirstName,
                professional.LastName,
                professional.Email,
                professional.Profession,
                professional.Status.ToCode(),
                links.Select(l => l.ToResponse(professional.Email, now)).ToList()));
            await outboxWriter.EnqueueAsync(
                AdminAuditEvents.RoutingKey, AdminAuditEvents.Create(user, "support-view", "professional", professional.Id.ToString(), null, now), cancellationToken);
        }

        if (found.Count == 0)
        {
            await outboxWriter.EnqueueAsync(
                AdminAuditEvents.RoutingKey, AdminAuditEvents.Create(user, "support-view", "professional", "none", null, now), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success<IReadOnlyList<SupportProfessionalAccountResponse>>(accounts);
    }
}
