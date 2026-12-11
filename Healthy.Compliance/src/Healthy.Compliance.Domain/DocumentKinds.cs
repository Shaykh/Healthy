namespace Healthy.Compliance.Domain;

/// <summary>Types de justificatif acceptés (valeurs du contrat : <c>DocumentUpload.kind</c>) et nature du dossier qu'ils déduisent.</summary>
public static class DocumentKinds
{
    /// <summary>Diplôme (professionnel).</summary>
    public const string Diploma = "diploma";

    /// <summary>Inscription à l'Ordre (professionnel).</summary>
    public const string OrderRegistration = "order_registration";

    /// <summary>Autorisation d'exercer (professionnel).</summary>
    public const string PracticeAuthorisation = "practice_authorisation";

    /// <summary>Autorisation de l'établissement (établissement, RG-012).</summary>
    public const string EstablishmentAuthorisation = "establishment_authorisation";

    /// <summary>Pièce d'identité (professionnel).</summary>
    public const string Identity = "identity";

    /// <summary>Tous les types acceptés.</summary>
    public static readonly IReadOnlyList<string> All =
        [Diploma, OrderRegistration, PracticeAuthorisation, EstablishmentAuthorisation, Identity];

    /// <summary>Indique si <paramref name="kind"/> est un type de justificatif connu.</summary>
    public static bool IsKnown(string? kind) => kind is not null && All.Contains(kind, StringComparer.Ordinal);

    /// <summary>Nature du dossier déduite du type : <c>establishment_authorisation</c> désigne un établissement, les autres un professionnel.</summary>
    /// <param name="kind">Type de justificatif connu.</param>
    public static string SubjectKindOf(string kind) =>
        kind == EstablishmentAuthorisation ? SubjectKinds.Establishment : SubjectKinds.Professional;
}
