namespace Healthy.Staff.Domain;

/// <summary>Types de justificatifs d'un professionnel (RG-010), tels que publiés par <c>compliance.verification-document-added</c>.</summary>
public static class DocumentKinds
{
    /// <summary>Diplôme.</summary>
    public const string Diploma = "diploma";

    /// <summary>Justificatif d'inscription à l'Ordre.</summary>
    public const string OrderRegistration = "order_registration";

    /// <summary>Autorisation d'exercer (profession sans Ordre).</summary>
    public const string PracticeAuthorisation = "practice_authorisation";

    /// <summary>Pièce d'identité.</summary>
    public const string Identity = "identity";

    /// <summary>Nature de sujet « professionnel » de l'événement de dépôt.</summary>
    public const string ProfessionalSubject = "professional";
}
