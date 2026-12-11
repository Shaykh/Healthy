using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>Erreurs métier de la plateforme dans Staff, avec leurs codes stables <c>&lt;domaine&gt;.&lt;raison&gt;</c> (contrat <c>openapi.yaml</c>).</summary>
public static class StaffErrors
{
    /// <summary>Extension du problem+json de <c>staff.missing_document</c> : codes des pièces manquantes (<see cref="DocumentKinds"/>), traduits par le client.</summary>
    public const string MissingDocumentsExtension = "missingDocuments";

    /// <summary>
    /// RG-010 : pièce(s) manquante(s). Les codes sont portés par l'extension <see cref="MissingDocumentsExtension"/> pour que le client les
    /// affiche dans la langue de l'utilisateur ; le message (anglais) ne sert qu'aux journaux et aux appels directs de l'API.
    /// </summary>
    public static Error MissingDocument(IEnumerable<string> kinds)
    {
        var codes = kinds.ToArray();
        return Error.Validation("staff.missing_document", $"Missing document(s) for the submission: {string.Join(", ", codes)}.")
            .WithExtension(MissingDocumentsExtension, codes);
    }

    /// <summary>RG-010 : numéro d'inscription à l'Ordre manquant pour une profession à Ordre.</summary>
    public static readonly Error MissingOrderNumber = Error.Validation(
        "staff.missing_order_number", "The order registration number is required for this profession.");

    /// <summary>RG-011 : seul un professionnel vérifié peut être praticien.</summary>
    public static readonly Error PractitionerRequiresVerification = Error.Validation(
        "staff.practitioner_requires_verification", "Only a verified professional can hold the practitioner role.");

    /// <summary>RG-017 : un établissement garde au moins un administrateur actif.</summary>
    public static readonly Error LastEstablishmentAdmin = Error.InvalidOperation(
        "staff.last_establishment_admin", "An establishment must keep at least one active administrator.");

    /// <summary>RG-017 : invitation de plus de 7 jours.</summary>
    public static readonly Error InvitationExpired = Error.Validation(
        "staff.invitation_expired", "The invitation has expired.");

    /// <summary>L'invitation n'est plus en attente (déjà acceptée ou annulée).</summary>
    public static readonly Error InvitationNotPending = Error.Conflict(
        "staff.invitation_not_pending", "The invitation is not pending anymore.");

    /// <summary>RG-018 : durée d'acte invalide.</summary>
    public static readonly Error ActDurationInvalid = Error.Validation(
        "staff.act_duration_invalid", "The act duration must be a multiple of 5 minutes between 5 and 240.");

    /// <summary>RG-018 : libellé ou montant d'acte invalide.</summary>
    public static Error ActInvalid(string message) => Error.Validation("staff.act_invalid", message);

    /// <summary>RG-014 : un refus ou une suspension est toujours motivé.</summary>
    public static readonly Error ReasonRequired = Error.Validation("verification.reason_required", "A reason is required.");

    /// <summary>Transition interdite par le cycle de vie du § 3 des spécifications.</summary>
    public static Error InvalidTransition(string from, string action) => Error.InvalidOperation(
        "staff.invalid_transition", $"The action '{action}' is not allowed in status '{from}'.");

    /// <summary>Profil incomplet (prénom, nom ou profession).</summary>
    public static Error InvalidProfile(string message) => Error.Validation("staff.invalid_profile", message);

    /// <summary>Profession ou spécialité absente du référentiel ou désactivée.</summary>
    public static Error InvalidReferentialCode(string kind, string code) => Error.Validation(
        "staff.invalid_referential_code", $"The {kind} code '{code}' is unknown or inactive.");

    /// <summary>Rôles d'appartenance vides ou inconnus.</summary>
    public static readonly Error InvalidRoles = Error.Validation("staff.invalid_roles", "At least one known establishment role is required.");

    /// <summary>L'adresse e-mail du compte est absente du jeton et du profil.</summary>
    public static readonly Error EmailRequired = Error.Validation("staff.email_required", "The account has no email address.");

    /// <summary>Adresse e-mail d'invitation invalide.</summary>
    public static readonly Error InvalidEmail = Error.Validation("staff.invalid_email", "The email address is not valid.");

    /// <summary>La personne invitée est déjà membre ou invitée.</summary>
    public static readonly Error AlreadyMember = Error.Conflict("staff.already_member", "This person is already a member or has a pending invitation.");

    /// <summary>Professionnel introuvable.</summary>
    public static Error ProfessionalNotFound(object id) => Error.NotFound("staff.professional_not_found", "Professional", id);

    /// <summary>Appartenance introuvable (ou hors portée : même réponse).</summary>
    public static Error MembershipNotFound(Guid id) => Error.NotFound("staff.membership_not_found", "Membership", id);

    /// <summary>Acte introuvable (ou hors portée : même réponse).</summary>
    public static Error ActNotFound(Guid id) => Error.NotFound("staff.act_not_found", "Act", id);

    /// <summary>Le professionnel d'un acte n'est pas praticien actif de l'établissement actif : hors portée (ABAC), même réponse qu'une ressource inconnue.</summary>
    public static Error ActProfessionalNotPractitioner(Guid professionalId) => Error.NotFound("staff.act_professional_not_practitioner", "Professional", professionalId);

    /// <summary>Invitation introuvable, jeton inconnu ou adresse différente (même réponse, sécurité § 1 point 4).</summary>
    public static readonly Error InvitationNotFound = Error.NotFound("staff.invitation_not_found", "Invitation", "unknown");
}
