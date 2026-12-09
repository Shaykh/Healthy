using FluentValidation;

namespace Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;

/// <summary>Valide la requête de lien.</summary>
public sealed class GetVerificationDocumentLinkQueryValidator : AbstractValidator<GetVerificationDocumentLinkQuery>
{
    /// <summary>Initialise les règles.</summary>
    public GetVerificationDocumentLinkQueryValidator() => RuleFor(q => q.DocumentId).NotEmpty();
}
