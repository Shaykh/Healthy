using FluentValidation;

namespace Healthy.Compliance.Application.Queries.GetConsentRequirements;

/// <summary>Validateur de la requête sans paramètre (exigé par la convention : toute requête a un validateur).</summary>
public sealed class GetConsentRequirementsQueryValidator : AbstractValidator<GetConsentRequirementsQuery>;
