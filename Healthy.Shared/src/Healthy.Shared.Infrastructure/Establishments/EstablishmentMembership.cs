namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>Appartenance à un établissement, telle que portée par le claim <c>establishments</c> : identifiant et rôles détenus dans cet établissement.</summary>
/// <param name="Id">Identifiant de l'établissement.</param>
/// <param name="Roles">Rôles d'établissement (sécurité § 2.2), éventuellement vides.</param>
public sealed record EstablishmentMembership(Guid Id, IReadOnlyList<string> Roles);
