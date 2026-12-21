using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Commands.ImportCoverageCatalog;

/// <summary>Prestation du fichier importé ; une part absente (<see langword="null"/>) est refusée à l'import (contrat : champ obligatoire, REV-14-009).</summary>
public sealed record CoveredServiceInput(string Code, string Label, decimal? PatientShareRate);

/// <summary>Commande d'import du catalogue CMU (<c>adminImportCoverageCatalog</c>, POL-192) : remplace la version en vigueur par une nouvelle version.</summary>
/// <param name="Source">Origine du fichier.</param>
/// <param name="ReferenceDate">Date de référence, non future.</param>
/// <param name="CoveredServices">Prestations couvertes.</param>
/// <param name="ConventionedEstablishmentIds">Établissements conventionnés.</param>
public sealed record ImportCoverageCatalogCommand(
    string Source, DateOnly ReferenceDate, IReadOnlyList<CoveredServiceInput> CoveredServices, IReadOnlyList<Guid> ConventionedEstablishmentIds)
    : ICommand<Result<CoverageCatalogResponse>>;
