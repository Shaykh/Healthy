using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>
/// Appartenance d'un professionnel à un établissement (RG-011, RG-016, RG-017), soumise à la RLS (<see cref="IEstablishmentScoped"/>). Une invitation devient une
/// appartenance active à l'acceptation ; elle expire 7 jours après son envoi. Le jeton n'est conservé que par l'empreinte de sa partie aléatoire (<see cref="InvitationToken"/>).
/// </summary>
public sealed class Membership : AggregateRoot, IEstablishmentScoped
{
    /// <summary>Durée de validité d'une invitation (RG-017).</summary>
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private Membership()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Identifiant du professionnel ; absent tant que l'invitation n'est pas acceptée (sauf si l'adresse est déjà celle d'un professionnel connu).</summary>
    public Guid? ProfessionalId { get; private set; }

    /// <summary>Adresse e-mail de l'invité ou du membre (minuscules).</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Rôles détenus dans l'établissement.</summary>
    public IReadOnlyList<string> Roles { get; private set; } = [];

    /// <summary>Statut enregistré ; voir <see cref="EffectiveStatus"/> pour l'expiration.</summary>
    public MembershipStatus Status { get; private set; }

    /// <summary>Empreinte SHA-256 de la partie aléatoire du jeton d'invitation ; <see langword="null"/> pour une appartenance sans invitation.</summary>
    public string? TokenHash { get; private set; }

    /// <summary>Expiration de l'invitation.</summary>
    public DateTime? ExpiresAt { get; private set; }

    /// <summary>Identifiant Keycloak de l'invitant ou du créateur.</summary>
    public string? InvitedBy { get; private set; }

    /// <summary>Date d'acceptation.</summary>
    public DateTime? AcceptedAt { get; private set; }

    /// <summary>
    /// Vrai pour le créateur non vérifié d'un cabinet (RG-016) : le rôle <c>practitioner</c> lui est ajouté à sa vérification (RG-011 prime, D9).
    /// </summary>
    public bool PendingPractitionerGrant { get; private set; }

    /// <summary>Administrateur actif de l'établissement (RG-017).</summary>
    public bool IsActiveAdmin => Status == MembershipStatus.Active && Roles.Contains(EstablishmentRoles.EstablishmentAdmin);

    /// <summary>Praticien actif de l'établissement : appartenance active portant le rôle <c>practitioner</c> (actes, RG-018).</summary>
    public bool IsActivePractitioner => Status == MembershipStatus.Active && Roles.Contains(EstablishmentRoles.Practitioner);

    /// <summary>Statut à l'instant donné : une invitation non acceptée après son expiration est <see cref="MembershipStatus.Expired"/>.</summary>
    public MembershipStatus EffectiveStatus(DateTime now) =>
        Status == MembershipStatus.Invited && ExpiresAt is { } expiresAt && now > expiresAt ? MembershipStatus.Expired : Status;

    /// <summary>Crée une invitation valable 7 jours.</summary>
    /// <param name="establishmentId">Établissement invitant.</param>
    /// <param name="email">Adresse de l'invité.</param>
    /// <param name="roles">Rôles proposés.</param>
    /// <param name="professionalId">Professionnel déjà connu pour cette adresse, ou <see langword="null"/>.</param>
    /// <param name="professionalVerified">Le professionnel connu est vérifié (RG-011).</param>
    /// <param name="tokenHash">Empreinte de la partie aléatoire du jeton.</param>
    /// <param name="invitedBy">Identifiant Keycloak de l'invitant.</param>
    /// <param name="now">Instant de l'envoi.</param>
    public static Result<Membership> Invite(
        Guid establishmentId, string email, IReadOnlyList<string> roles, Guid? professionalId, bool professionalVerified, string tokenHash, string invitedBy, DateTime now)
    {
        var validated = ValidateRoles(roles, professionalVerified);
        if (validated.IsFailure)
            return Result.Failure<Membership>(validated.Error);

        return Result.Success(new Membership
        {
            EstablishmentId = establishmentId,
            ProfessionalId = professionalId,
            Email = Professional.NormaliseEmail(email),
            Roles = Distinct(roles),
            Status = MembershipStatus.Invited,
            TokenHash = tokenHash,
            ExpiresAt = now + InvitationLifetime,
            InvitedBy = invitedBy
        });
    }

    /// <summary>Crée l'appartenance active du créateur d'un établissement (RG-016).</summary>
    public static Membership CreateActive(Guid establishmentId, Guid professionalId, string email, IReadOnlyList<string> roles, bool pendingPractitionerGrant, DateTime now) => new()
    {
        EstablishmentId = establishmentId,
        ProfessionalId = professionalId,
        Email = Professional.NormaliseEmail(email),
        Roles = Distinct(roles),
        Status = MembershipStatus.Active,
        AcceptedAt = now,
        PendingPractitionerGrant = pendingPractitionerGrant
    };

    /// <summary>Valide des rôles : non vide, rôles connus, <c>practitioner</c> réservé à un professionnel vérifié (RG-011).</summary>
    public static Result ValidateRoles(IReadOnlyList<string> roles, bool professionalVerified)
    {
        if (roles.Count == 0 || roles.Any(r => !EstablishmentRoles.All.Contains(r)))
            return Result.Failure(StaffErrors.InvalidRoles);
        if (roles.Contains(EstablishmentRoles.Practitioner) && !professionalVerified)
            return Result.Failure(StaffErrors.PractitionerRequiresVerification);
        return Result.Success();
    }

    /// <summary>Accepte l'invitation (RG-017) : en attente et non expirée ; RG-011 revérifiée à l'acceptation.</summary>
    public Result Accept(Guid professionalId, bool professionalVerified, DateTime now)
    {
        if (Status != MembershipStatus.Invited)
            return Result.Failure(StaffErrors.InvitationNotPending);
        if (EffectiveStatus(now) == MembershipStatus.Expired)
            return Result.Failure(StaffErrors.InvitationExpired);
        if (Roles.Contains(EstablishmentRoles.Practitioner) && !professionalVerified)
            return Result.Failure(StaffErrors.PractitionerRequiresVerification);

        ProfessionalId = professionalId;
        Status = MembershipStatus.Active;
        AcceptedAt = now;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Remplace les rôles (RG-011) ; refusé si le dernier administrateur actif perdrait son rôle (RG-017).</summary>
    public Result ChangeRoles(IReadOnlyList<string> roles, bool professionalVerified, bool isLastActiveAdmin)
    {
        if (Status is not (MembershipStatus.Active or MembershipStatus.Invited))
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "change-roles"));

        var validated = ValidateRoles(roles, professionalVerified);
        if (validated.IsFailure)
            return validated;
        if (IsActiveAdmin && isLastActiveAdmin && !roles.Contains(EstablishmentRoles.EstablishmentAdmin))
            return Result.Failure(StaffErrors.LastEstablishmentAdmin);

        Roles = Distinct(roles);
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>Retire un membre actif ou annule une invitation ; refusé pour le dernier administrateur actif (RG-017).</summary>
    public Result Revoke(bool isLastActiveAdmin)
    {
        if (Status is not (MembershipStatus.Active or MembershipStatus.Invited))
            return Result.Failure(StaffErrors.InvalidTransition(Status.ToCode(), "revoke"));
        if (IsActiveAdmin && isLastActiveAdmin)
            return Result.Failure(StaffErrors.LastEstablishmentAdmin);

        Status = MembershipStatus.Revoked;
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>Ajoute le rôle <c>practitioner</c> promis au créateur d'un cabinet quand il est devenu vérifié (RG-016, RG-011).</summary>
    /// <returns><see langword="true"/> si les rôles ont changé.</returns>
    public bool GrantPractitionerIfPending()
    {
        if (!PendingPractitionerGrant)
            return false;

        PendingPractitionerGrant = false;
        if (Status == MembershipStatus.Active && !Roles.Contains(EstablishmentRoles.Practitioner))
        {
            Roles = [.. Roles, EstablishmentRoles.Practitioner];
            UpdatedAt = DateTime.UtcNow;
        }

        return true;
    }

    private static IReadOnlyList<string> Distinct(IReadOnlyList<string> roles) => roles.Distinct(StringComparer.Ordinal).ToList();
}
