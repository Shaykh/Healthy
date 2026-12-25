using System.Globalization;

namespace Healthy.Notification.Application.Email;

/// <summary>
/// Gabarits d'e-mail en français (D8), versionnés par <see cref="Version"/> : toute modification de texte incrémente la version et figure à la note de réalisation.
/// Chaque gabarit ne contient que ce dont le destinataire a besoin : jamais d'identifiant interne, de téléphone ni de donnée de santé.
/// </summary>
public static class EmailTemplates
{
    /// <summary>Version des gabarits.</summary>
    public const string Version = "2";

    private const string Signature = "L'équipe Seneya";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly Dictionary<string, string> RoleLabels = new(StringComparer.Ordinal)
    {
        ["establishment_admin"] = "administrateur de l'établissement",
        ["practitioner"] = "praticien",
        ["secretary"] = "secrétaire",
        ["reception"] = "accueil"
    };

    /// <summary>Invitation à rejoindre un établissement (le lien porte le jeton à usage unique).</summary>
    public static RenderedEmail MemberInvitation(string invitationLink, DateTime expiresAt, IReadOnlyList<string> roles)
    {
        var labels = string.Join(", ", roles.Select(r => RoleLabels.GetValueOrDefault(r, r)));
        return new RenderedEmail(
            "Invitation à rejoindre un établissement sur Seneya",
            $"Bonjour,\n\nVous êtes invité(e) à rejoindre un établissement sur Seneya (rôle : {labels}).\n\n"
            + $"Pour accepter l'invitation, connectez-vous ou créez votre compte avec cette adresse e-mail, puis ouvrez le lien suivant :\n{invitationLink}\n\n"
            + "Pour votre première connexion, utilisez le portail pro sur un ordinateur. Si la double authentification vous est demandée, "
            + "un QR code s'affiche à l'écran : scannez-le avec l'application d'authentification de votre téléphone.\n\n"
            + $"Ce lien est valable jusqu'au {expiresAt.ToString("dd/MM/yyyy", French)} et ne peut servir qu'une fois.\n\n{Signature}");
    }

    /// <summary>Profil professionnel vérifié.</summary>
    public static RenderedEmail ProfessionalVerified(string firstName) => new(
        "Votre profil est vérifié",
        $"Bonjour {firstName},\n\nVotre profil professionnel a été vérifié. Le badge « Profil vérifié » apparaît désormais sur votre profil.\n\n{Signature}");

    /// <summary>Profil professionnel refusé, avec le motif.</summary>
    public static RenderedEmail ProfessionalRejected(string firstName, string reason) => new(
        "Votre profil n'a pas été validé",
        $"Bonjour {firstName},\n\nVotre profil professionnel n'a pas pu être validé.\nMotif : {reason}\n\n"
        + $"Vous pouvez corriger votre profil puis le soumettre de nouveau.\n\n{Signature}");

    /// <summary>Professionnel suspendu, avec le motif.</summary>
    public static RenderedEmail ProfessionalSuspended(string firstName, string reason, DateTime? until) => new(
        "Votre profil est suspendu",
        $"Bonjour {firstName},\n\nVotre profil professionnel est suspendu.\nMotif : {reason}\n{Until(until)}\n{Signature}");

    /// <summary>Établissement vérifié.</summary>
    public static RenderedEmail EstablishmentVerified(string establishmentName) => new(
        $"{establishmentName} : établissement vérifié",
        $"Bonjour,\n\nL'établissement « {establishmentName} » a été vérifié. Il sera publié dès qu'un praticien vérifié en sera membre.\n\n{Signature}");

    /// <summary>Établissement refusé, avec le motif.</summary>
    public static RenderedEmail EstablishmentRejected(string establishmentName, string reason) => new(
        $"{establishmentName} : dossier refusé",
        $"Bonjour,\n\nLe dossier de l'établissement « {establishmentName} » n'a pas pu être validé.\nMotif : {reason}\n\n"
        + $"Vous pouvez corriger le dossier puis le soumettre de nouveau.\n\n{Signature}");

    /// <summary>Établissement suspendu, avec le motif.</summary>
    public static RenderedEmail EstablishmentSuspended(string establishmentName, string reason, DateTime? until) => new(
        $"{establishmentName} : établissement suspendu",
        $"Bonjour,\n\nL'établissement « {establishmentName} » est suspendu.\nMotif : {reason}\n{Until(until)}\n{Signature}");

    /// <summary>Alerte à l'équipe de vérification : un profil professionnel est soumis.</summary>
    public static RenderedEmail VerificationAlertProfessional() => new(
        "Nouveau profil professionnel à vérifier",
        $"Un profil professionnel vient d'être soumis. Il est disponible dans la file « Vérifications » du back-office.\n\n{Signature}");

    /// <summary>Alerte à l'équipe de vérification : un établissement est soumis.</summary>
    public static RenderedEmail VerificationAlertEstablishment() => new(
        "Nouvel établissement à vérifier",
        $"Un établissement vient d'être soumis. Il est disponible dans la file « Vérifications » du back-office.\n\n{Signature}");

    private static string Until(DateTime? until) =>
        until is { } date ? $"Fin prévue : {date.ToString("dd/MM/yyyy", French)}.\n" : string.Empty;
}
