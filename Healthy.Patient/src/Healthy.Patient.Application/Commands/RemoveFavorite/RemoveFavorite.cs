using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.RemoveFavorite;

/// <summary>Retire un favori (<c>removeFavorite</c>, POL-120, <c>self</c>).</summary>
public sealed record RemoveFavoriteCommand(Guid FavoriteId) : ICommand<Result>;

/// <summary>Validateur de <see cref="RemoveFavoriteCommand"/>.</summary>
public sealed class RemoveFavoriteCommandValidator : AbstractValidator<RemoveFavoriteCommand>
{
    public RemoveFavoriteCommandValidator() => RuleFor(x => x.FavoriteId).NotEmpty();
}

/// <summary>Retire un favori du patient connecté ; le favori d'un autre patient est introuvable (<c>404</c>, la RLS le cache aussi en base).</summary>
public sealed class RemoveFavoriteCommandHandler(
    CurrentPatientResolver resolver,
    IFavoriteRepository favorites,
    IEstablishmentContextAccessor contextAccessor,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveFavoriteCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveFavoriteCommand command, CancellationToken cancellationToken)
    {
        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Failure(PatientErrors.ProfileNotFound);

        using (contextAccessor.Use(null, caller.Id))
        {
            var favorite = await favorites.FindAsync(caller.Id, command.FavoriteId, cancellationToken);
            if (favorite is null)
                return Result.Failure(PatientErrors.FavoriteNotFound(command.FavoriteId));

            favorites.Remove(favorite);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
    }
}
