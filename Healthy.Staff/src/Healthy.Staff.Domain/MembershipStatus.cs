namespace Healthy.Staff.Domain;

/// <summary>Statut d'une appartenance à un établissement.</summary>
public enum MembershipStatus
{
    /// <summary>Invitation envoyée, non acceptée.</summary>
    Invited = 0,

    /// <summary>Appartenance active (effet à l'acceptation, RG-017).</summary>
    Active = 1,

    /// <summary>Retirée ou invitation annulée.</summary>
    Revoked = 2,

    /// <summary>Invitation non acceptée au bout de 7 jours (RG-017).</summary>
    Expired = 3
}

/// <summary>Codes du contrat des statuts d'appartenance.</summary>
public static class MembershipStatusExtensions
{
    /// <summary>Code du statut tel qu'exposé par l'API et les événements.</summary>
    public static string ToCode(this MembershipStatus status) => status switch
    {
        MembershipStatus.Invited => "invited",
        MembershipStatus.Active => "active",
        MembershipStatus.Revoked => "revoked",
        MembershipStatus.Expired => "expired",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}
