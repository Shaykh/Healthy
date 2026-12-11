using FluentValidation;

namespace Healthy.Directory.Application.Queries.SupportGetEstablishments;

/// <summary>Validateur de <see cref="SupportGetEstablishmentsQuery"/> : 1 à 50 UUID distincts, séparés par des virgules (S1, S2).</summary>
public sealed class SupportGetEstablishmentsQueryValidator : AbstractValidator<SupportGetEstablishmentsQuery>
{
    /// <summary>Nombre maximal d'identifiants distincts.</summary>
    public const int MaxIds = 50;

    public SupportGetEstablishmentsQueryValidator()
    {
        RuleFor(x => x.Ids)
            .NotNull()
            .Must(ids => SupportGetEstablishmentsQuery.ParseIds(ids) is not null)
            .WithMessage("'ids' must contain one or more comma-separated UUIDs.")
            .Must(ids => (SupportGetEstablishmentsQuery.ParseIds(ids)?.Count ?? 0) <= MaxIds)
            .WithMessage($"'ids' must contain at most {MaxIds} distinct UUIDs.");
    }
}
