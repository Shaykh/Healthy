namespace Healthy.Compliance.Domain;

/// <summary>Nature du dossier auquel se rattache un justificatif (valeurs du contrat : <c>Document.subjectKind</c>).</summary>
public static class SubjectKinds
{
    /// <summary>Dossier d'un professionnel.</summary>
    public const string Professional = "professional";

    /// <summary>Dossier d'un établissement.</summary>
    public const string Establishment = "establishment";
}
