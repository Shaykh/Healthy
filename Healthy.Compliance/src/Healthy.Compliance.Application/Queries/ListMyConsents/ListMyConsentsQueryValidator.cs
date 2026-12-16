using FluentValidation;

namespace Healthy.Compliance.Application.Queries.ListMyConsents;

/// <summary>Valide la requête (un identifiant fourni ne peut pas être vide).</summary>
public sealed class ListMyConsentsQueryValidator : AbstractValidator<ListMyConsentsQuery>
{
    /// <summary>Initialise les règles.</summary>
    public ListMyConsentsQueryValidator() => RuleFor(q => q.PatientId).NotEqual(Guid.Empty);
}
