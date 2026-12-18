using Asp.Versioning;
using Healthy.Compliance.Application.Commands.ImportCoverageCatalog;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Compliance.Api.Controllers;

/// <summary>Administration du catalogue de couverture CMU (D9), réservée à <c>platform_admin</c> (POL-192).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/admin/coverage")]
[Route("api/v{version:apiVersion}/admin/coverage")]
public sealed class AdminCoverageController : ControllerBase
{
    /// <summary>Remplace atomiquement le catalogue en vigueur par une nouvelle version (<c>adminImportCoverageCatalog</c>) ; <c>Idempotency-Key</c> obligatoire.</summary>
    [HttpPut("catalog")]
    [Idempotent]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(CoverageCatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import(
        [FromServices] ICommandHandler<ImportCoverageCatalogCommand, Result<CoverageCatalogResponse>> handler,
        [FromBody] CoverageCatalogImportRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ImportCoverageCatalogCommand(
            request.Source ?? string.Empty,
            request.ReferenceDate ?? default,
            (request.CoveredServices ?? []).Select(s => new CoveredServiceInput(s.Code ?? string.Empty, s.Label ?? string.Empty, s.PatientShareRate)).ToList(),
            request.ConventionedEstablishmentIds ?? []);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Liste les versions importées, de la plus récente (en vigueur) à la plus ancienne (<c>listCoverageCatalogVersions</c>).</summary>
    [HttpGet("catalog/versions")]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(IReadOnlyList<CoverageCatalogVersionSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListVersions(
        [FromServices] IQueryHandler<ListCoverageCatalogVersionsQuery, Result<IReadOnlyList<CoverageCatalogVersionSummaryResponse>>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListCoverageCatalogVersionsQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}

/// <summary>Prestation du corps de l'import (contrat : <c>CoveredService</c>).</summary>
public sealed class CoveredServiceRequest
{
    /// <summary>Code de la prestation.</summary>
    public string? Code { get; set; }

    /// <summary>Libellé.</summary>
    public string? Label { get; set; }

    /// <summary>Part restant à la charge du patient (0 à 1) ; obligatoire au contrat : une valeur absente est refusée (<c>400</c> <c>compliance.invalid_coverage_catalog</c>).</summary>
    public decimal? PatientShareRate { get; set; }
}

/// <summary>Corps de <c>adminImportCoverageCatalog</c> (contrat : <c>CoverageCatalogImport</c>).</summary>
public sealed class CoverageCatalogImportRequest
{
    /// <summary>Origine du fichier.</summary>
    public string? Source { get; set; }

    /// <summary>Date de référence.</summary>
    public DateOnly? ReferenceDate { get; set; }

    /// <summary>Prestations couvertes.</summary>
    public List<CoveredServiceRequest>? CoveredServices { get; set; }

    /// <summary>Établissements conventionnés.</summary>
    public List<Guid>? ConventionedEstablishmentIds { get; set; }
}
