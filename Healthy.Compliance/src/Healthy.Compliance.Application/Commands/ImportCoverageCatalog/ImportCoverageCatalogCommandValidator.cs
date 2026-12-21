using FluentValidation;

namespace Healthy.Compliance.Application.Commands.ImportCoverageCatalog;

/// <summary>
/// Validateur de la commande (exigé par la convention). Les règles de contenu du catalogue (source, date, prestations, parts, établissements) sont portées
/// par <c>CoverageCatalogVersion.Import</c> : elles répondent toutes par le même code stable <c>compliance.invalid_coverage_catalog</c>.
/// </summary>
public sealed class ImportCoverageCatalogCommandValidator : AbstractValidator<ImportCoverageCatalogCommand>;
