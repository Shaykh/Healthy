namespace Healthy.Notification.Application.Email;

/// <summary>Adresse de l'équipe de vérification (<c>Notification:VerificationTeamEmail</c>) qui reçoit les alertes de soumission ; absente : aucune alerte.</summary>
public interface IVerificationTeamAddress
{
    /// <summary>Adresse configurée, ou <see langword="null"/>.</summary>
    string? Address { get; }
}
