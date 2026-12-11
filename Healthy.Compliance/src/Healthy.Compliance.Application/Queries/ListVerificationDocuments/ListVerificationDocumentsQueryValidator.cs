using FluentValidation;

namespace Healthy.Compliance.Application.Queries.ListVerificationDocuments;

/// <summary>Valide la requête de liste.</summary>
public sealed class ListVerificationDocumentsQueryValidator : AbstractValidator<ListVerificationDocumentsQuery>
{
    /// <summary>Initialise les règles.</summary>
    public ListVerificationDocumentsQueryValidator() => RuleFor(q => q.SubjectId).NotEmpty();
}
