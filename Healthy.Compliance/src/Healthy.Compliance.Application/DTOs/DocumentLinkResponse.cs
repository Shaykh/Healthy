namespace Healthy.Compliance.Application.DTOs;

/// <summary>Lien de lecture temporaire (contrat : <c>DocumentLink</c>).</summary>
public sealed record DocumentLinkResponse
{
    /// <summary>Adresse signée.</summary>
    public string Url { get; init; } = string.Empty;
    /// <summary>Date (UTC) d'expiration.</summary>
    public DateTime ExpiresAt { get; init; }
}
