using Healthy.Staff.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace Healthy.Staff.Infrastructure.Invitations;

/// <summary>
/// Construit le lien d'invitation vers le portail professionnel : <c>{Invitations:BaseUrl}/{jeton}</c>. Le jeton ne figure que dans ce lien, envoyé par Notification
/// (jamais journalisé).
/// </summary>
public sealed class InvitationLinkBuilder(IConfiguration configuration) : IInvitationLinkBuilder
{
    /// <summary>Adresse de base par défaut (développement : portail professionnel local).</summary>
    public const string DefaultBaseUrl = "http://localhost:4200/invitation";

    /// <inheritdoc />
    public string Build(string token)
    {
        var baseUrl = configuration["Invitations:BaseUrl"];
        return $"{(string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl).TrimEnd('/')}/{Uri.EscapeDataString(token)}";
    }
}
