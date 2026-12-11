namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.member-invited</c>) à l'invitation d'un membre (D8). Consommé par Notification seule (e-mail d'invitation). L'établissement est celui de l'enveloppe.
/// Porte l'adresse e-mail de l'invité et le lien d'invitation : classé <c>personal</c>, le lien (donc le jeton) n'est jamais journalisé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record MemberInvitedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de l'appartenance.</summary>
    public Guid MembershipId { get; init; }
    /// <summary>Adresse e-mail de l'invité (jamais journalisée en clair).</summary>
    public string Email { get; init; } = string.Empty;
    /// <summary>Rôles proposés.</summary>
    public IReadOnlyList<string> Roles { get; init; } = [];
    /// <summary>Date (UTC) d'expiration de l'invitation.</summary>
    public DateTime ExpiresAt { get; init; }
    /// <summary>Lien à usage unique portant le jeton (secret : ne jamais journaliser).</summary>
    public string InvitationLink { get; init; } = string.Empty;
}
