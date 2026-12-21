using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Favorites;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Favorites;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.AddFavorite;

/// <summary>Ajoute un favori (<c>addFavorite</c>, POL-120, <c>self</c>, <c>[Idempotent]</c> à l'API).</summary>
public sealed record AddFavoriteCommand(Guid TargetId, string TargetKind) : ICommand<Result<FavoriteResponse>>;

/// <summary>Validateur de <see cref="AddFavoriteCommand"/> : la nature inconnue est un <c>400</c> <c>common.validation</c>.</summary>
public sealed class AddFavoriteCommandValidator : AbstractValidator<AddFavoriteCommand>
{
    public AddFavoriteCommandValidator()
    {
        RuleFor(x => x.TargetId).NotEmpty();
        RuleFor(x => x.TargetKind).Must(FavoriteKinds.IsKnown).WithMessage("The favorite target kind must be 'professional' or 'establishment'.");
    }
}

/// <summary>
/// Ajoute la cible aux favoris du patient connecté. Ordre des refus : profil absent, cible inconnue ou non publiée dans la projection <c>directory_listings</c>
/// (<c>404</c> <c>directory.not_found</c>), doublon (<c>409</c> <c>patient.favorite_already_exists</c>), 51e favori (<c>409</c> <c>patient.favorite_limit_reached</c>, RG-028).
/// Le doublon et la limite sont revérifiés sous verrou de la ligne du patient (<see cref="IFavoriteRepository.AddWithinLimitAsync"/>, REV-14-005) : deux ajouts simultanés sont sérialisés, et l'unicité en base reste le dernier garde-fou (<c>409</c>, jamais une erreur serveur).
/// </summary>
public sealed class AddFavoriteCommandHandler(
    CurrentPatientResolver resolver,
    IFavoriteRepository favorites,
    IEstablishmentContextAccessor contextAccessor,
    TimeProvider timeProvider) : ICommandHandler<AddFavoriteCommand, Result<FavoriteResponse>>
{
    public async Task<Result<FavoriteResponse>> HandleAsync(AddFavoriteCommand command, CancellationToken cancellationToken)
    {
        if (!FavoriteKinds.IsKnown(command.TargetKind))
            return Result.Failure<FavoriteResponse>(Error.Validation("The favorite target kind must be 'professional' or 'establishment'."));

        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Failure<FavoriteResponse>(PatientErrors.ProfileNotFound);

        var listing = await favorites.FindListingAsync(command.TargetKind, command.TargetId, cancellationToken);
        if (listing is not { Published: true })
            return Result.Failure<FavoriteResponse>(PatientErrors.DirectoryTargetNotFound(command.TargetId));

        using (contextAccessor.Use(null, caller.Id))
        {
            if (await favorites.ExistsAsync(caller.Id, command.TargetKind, command.TargetId, cancellationToken))
                return Result.Failure<FavoriteResponse>(PatientErrors.FavoriteAlreadyExists);

            if (await favorites.CountAsync(caller.Id, cancellationToken) >= Favorite.MaxPerPatient)
                return Result.Failure<FavoriteResponse>(PatientErrors.FavoriteLimitReached);

            var created = Favorite.Create(caller.Id, command.TargetKind, command.TargetId, timeProvider.GetUtcNow().UtcDateTime);
            if (created.IsFailure)
                return Result.Failure<FavoriteResponse>(created.Error);

            switch (await favorites.AddWithinLimitAsync(created.Value, Favorite.MaxPerPatient, cancellationToken))
            {
                case FavoriteAddOutcome.AlreadyExists:
                    return Result.Failure<FavoriteResponse>(PatientErrors.FavoriteAlreadyExists);
                case FavoriteAddOutcome.LimitReached:
                    return Result.Failure<FavoriteResponse>(PatientErrors.FavoriteLimitReached);
            }

            return Result.Success(new FavoriteResponse(created.Value.Id, listing.TargetId, listing.TargetKind, listing.DisplayName, listing.Published));
        }
    }
}
