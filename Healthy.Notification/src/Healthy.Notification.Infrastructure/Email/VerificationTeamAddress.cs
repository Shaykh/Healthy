using Healthy.Notification.Application.Email;
using Microsoft.Extensions.Configuration;

namespace Healthy.Notification.Infrastructure.Email;

/// <summary>Adresse de l'équipe de vérification lue dans <c>Notification:VerificationTeamEmail</c>.</summary>
public sealed class VerificationTeamAddress(IConfiguration configuration) : IVerificationTeamAddress
{
    /// <inheritdoc />
    public string? Address => configuration["Notification:VerificationTeamEmail"] is { Length: > 0 } value ? value : null;
}
