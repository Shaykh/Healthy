using Asp.Versioning;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;
using Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;
using Healthy.Directory.Application.Queries.SearchDirectory;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>Annuaire public : recherche et fiches (<c>x-service: Directory</c>, POL-100, anonyme ; US-020 à US-024).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/directory")]
public sealed class PublicDirectoryController : ControllerBase
{
    /// <summary>
    /// Recherche de professionnels et d'établissements (<c>searchDirectory</c>). Les champs nuls sont omis de chaque entrée ; <c>fields</c> (liste séparée par des virgules)
    /// réduit la réponse au mode « données réduites » (RG-027), <c>id</c> et <c>kind</c> étant toujours renvoyés.
    /// </summary>
    [HttpGet("search")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromServices] IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>> handler,
        [FromQuery] string? q,
        [FromQuery] string? specialty,
        [FromQuery] string? commune,
        [FromQuery] string? neighbourhood,
        [FromQuery] double? lat,
        [FromQuery] double? lon,
        [FromQuery] double? radiusKm,
        [FromQuery] DateTime? availableBefore,
        [FromQuery] int? maxFeeXof,
        [FromQuery] bool? acceptsCmu,
        [FromQuery] string? mode,
        [FromQuery] string? gender,
        [FromQuery] string? sort,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? fields,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SearchDirectoryQuery(q, specialty, commune, neighbourhood, lat, lon, radiusKm, availableBefore, maxFeeXof, acceptsCmu, mode, gender, sort, page, pageSize),
            cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var selected = string.IsNullOrWhiteSpace(fields)
            ? null
            : fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        var paged = result.Value;
        return Ok(new { items = paged.Items.Select(item => item.ToFieldMap(selected)).ToList(), page = paged.Page, pageSize = paged.PageSize, totalCount = paged.TotalCount });
    }

    /// <summary>Fiche publique d'un praticien (<c>getProfessionalPublicProfile</c>) ; <c>404</c> <c>directory.not_found</c> si elle n'est pas publiée.</summary>
    [HttpGet("professionals/{professionalId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProfessionalPublicProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfessional(
        [FromServices] IQueryHandler<GetProfessionalPublicProfileQuery, Result<ProfessionalPublicProfileResponse>> handler,
        Guid professionalId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetProfessionalPublicProfileQuery(professionalId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Fiche publique d'un établissement (<c>getEstablishmentPublicProfile</c>) ; <c>404</c> <c>directory.not_found</c> s'il n'est pas publié.</summary>
    [HttpGet("establishments/{establishmentId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(EstablishmentPublicProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEstablishment(
        [FromServices] IQueryHandler<GetEstablishmentPublicProfileQuery, Result<EstablishmentPublicProfileResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetEstablishmentPublicProfileQuery(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
