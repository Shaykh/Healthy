namespace Healthy.Staff.Domain;

/// <summary>Rôles que peut détenir un membre d'un établissement (<c>MembershipInput</c> du contrat).</summary>
public static class EstablishmentRoles
{
    /// <summary>Praticien (exige un professionnel vérifié, RG-011).</summary>
    public const string Practitioner = "practitioner";

    /// <summary>Administrateur de l'établissement (au moins un actif, RG-017).</summary>
    public const string EstablishmentAdmin = "establishment_admin";

    /// <summary>Rôles connus.</summary>
    public static readonly IReadOnlyList<string> All =
        ["practitioner", "replacement", "secretary", "reception", "establishment_billing", "establishment_admin"];
}
