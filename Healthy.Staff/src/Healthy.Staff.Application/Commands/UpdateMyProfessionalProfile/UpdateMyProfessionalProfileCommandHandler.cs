using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.UpdateMyProfessionalProfile;

/// <summary>
/// Crée le professionnel au premier appel (clé : <c>sub</c> du jeton, adresse : claim <c>email</c>) ou modifie son profil (D6). La profession et les spécialités nouvellement
/// choisies doivent exister et être actives dans le référentiel local (D15) ; une entrée désactivée reste acceptée sur un profil qui la porte déjà. Publie
/// <c>staff.professional-registered</c> au premier renseignement du profil (alimente Notification et la synchronisation Keycloak), puis
/// <c>staff.professional-profile-changed</c> (état public complet, pour Directory) à chaque appel réussi, inscription comprise.
/// </summary>
public sealed class UpdateMyProfessionalProfileCommandHandler(
    IProfessionalRepository professionals,
    ICurrentUser user,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateMyProfessionalProfileCommand, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(UpdateMyProfessionalProfileCommand command, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is null)
            return Result.Failure<ProfessionalResponse>(Error.Unauthenticated("An authenticated professional is required."));

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await professionals.GetByKeycloakUserIdAsync(user.Subject, cancellationToken);
        var professional = existing ?? Professional.CreateShell(user.Subject, user.Email);

        var codes = await CheckReferentialsAsync(command, professional, cancellationToken);
        if (codes.IsFailure)
            return Result.Failure<ProfessionalResponse>(codes.Error);

        if (professional.Email.Length == 0 && Professional.NormaliseEmail(user.Email).Length == 0)
            return Result.Failure<ProfessionalResponse>(StaffErrors.EmailRequired);

        var wasVerifiedOrPending = professional.Status is VerificationStatus.Verified or VerificationStatus.Pending;
        var updated = professional.UpdateProfile(
            command.FirstName, command.LastName, command.Gender, command.Profession, command.SpecialtyCodes, command.OrderNumber, command.Bio, user.Email, now);
        if (updated.IsFailure)
            return Result.Failure<ProfessionalResponse>(updated.Error);

        if (existing is null)
            await professionals.AddAsync(professional, cancellationToken);

        if (wasVerifiedOrPending && professional.Status == VerificationStatus.Draft)
        {
            // D6 : un champ vérifié a changé, le profil repasse à draft ; Directory recalcule la publication (RG-013).
            await outboxWriter.EnqueueAsync(
                "staff.professional-verification-withdrawn",
                new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = professional.Id, OccurredOn = now },
                cancellationToken);
        }

        if (updated.Value)
        {
            await outboxWriter.EnqueueAsync(
                "staff.professional-registered",
                new ProfessionalRegisteredIntegrationEvent
                {
                    ProfessionalId = professional.Id,
                    Email = professional.Email,
                    FirstName = professional.FirstName,
                    LastName = professional.LastName,
                    OccurredOn = now
                },
                cancellationToken);
        }

        // Itération 14 (D4) : état complet des attributs publics, à l'inscription et à chaque modification du profil (aucun e-mail).
        await outboxWriter.EnqueueAsync(
            "staff.professional-profile-changed",
            new ProfessionalProfileChangedIntegrationEvent
            {
                ProfessionalId = professional.Id,
                DisplayName = professional.DisplayName,
                Gender = professional.Gender,
                Profession = professional.Profession,
                SpecialtyCodes = professional.SpecialtyCodes,
                Bio = professional.Bio,
                OccurredOn = now
            },
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var documents = existing is null ? [] : await professionals.GetDocumentsAsync(professional.Id, cancellationToken);
        return Result.Success(professional.ToResponse(documents));
    }

    private async Task<Result> CheckReferentialsAsync(UpdateMyProfessionalProfileCommand command, Professional professional, CancellationToken cancellationToken)
    {
        var profession = command.Profession.Trim();
        if (profession != professional.Profession)
        {
            var entries = await professionals.GetReferentialsAsync(ReferentialProjection.ProfessionsKind, [profession], cancellationToken);
            if (!entries.Any(e => e.Code == profession && e.Active))
                return Result.Failure(StaffErrors.InvalidReferentialCode("profession", profession));
        }

        var added = command.SpecialtyCodes.Select(c => c.Trim()).Except(professional.SpecialtyCodes, StringComparer.Ordinal).Distinct(StringComparer.Ordinal).ToList();
        if (added.Count > 0)
        {
            var entries = await professionals.GetReferentialsAsync(ReferentialProjection.SpecialtiesKind, added, cancellationToken);
            var unknown = added.FirstOrDefault(code => !entries.Any(e => e.Code == code && e.Active));
            if (unknown is not null)
                return Result.Failure(StaffErrors.InvalidReferentialCode("specialty", unknown));
        }

        return Result.Success();
    }
}
