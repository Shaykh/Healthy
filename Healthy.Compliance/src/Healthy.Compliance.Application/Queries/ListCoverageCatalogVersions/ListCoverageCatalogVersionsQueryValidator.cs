using FluentValidation;

namespace Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;

/// <summary>Validateur de la requête sans paramètre (exigé par la convention : toute requête a un validateur).</summary>
public sealed class ListCoverageCatalogVersionsQueryValidator : AbstractValidator<ListCoverageCatalogVersionsQuery>;
