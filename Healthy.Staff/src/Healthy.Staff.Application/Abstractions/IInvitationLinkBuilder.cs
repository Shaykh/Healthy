namespace Healthy.Staff.Application.Abstractions;

/// <summary>
/// Construit le lien d'invitation (D8) à partir du jeton complet. L'adresse de base est une configuration du déploiement (portail professionnel). Le lien porte le jeton :
/// il n'est jamais journalisé.
/// </summary>
public interface IInvitationLinkBuilder
{
    /// <summary>Lien complet de l'invitation portant le jeton.</summary>
    /// <param name="token">Jeton complet (<see cref="Healthy.Staff.Domain.InvitationToken.Value"/>).</param>
    string Build(string token);
}
