using FluentValidation;

namespace Healthy.Compliance.Application.Queries.GetCoverageCatalog;

/// <summary>Validateur de la requête sans paramètre (exigé par la convention : toute requête a un validateur).</summary>
public sealed class GetCoverageCatalogQueryValidator : AbstractValidator<GetCoverageCatalogQuery>;
