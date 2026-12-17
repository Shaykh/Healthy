using Asp.Versioning;
using Healthy.Patient.Api.Contracts;
using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddDependent;
using Healthy.Patient.Application.Commands.AddDependentGuardian;
using Healthy.Patient.Application.Commands.AddFavorite;
using Healthy.Patient.Application.Commands.RemoveDependent;
using Healthy.Patient.Application.Commands.RemoveFavorite;
using Healthy.Patient.Application.Commands.RequestAccountDeletion;
using Healthy.Patient.Application.Commands.UpdateDependent;
using Healthy.Patient.Application.Commands.UpdateMyPatientProfile;
using Healthy.Patient.Application.Favorites;
using Healthy.Patient.Application.Queries.GetMyPatientProfile;
using Healthy.Patient.Application.Queries.ListMyDependents;
using Healthy.Patient.Application.Queries.ListMyFavorites;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Patient.Api.Controllers;

/// <summary>
/// Compte du patient connecté (<c>x-service: Patient</c>, itération 13) : profil, couvertures, personnes à charge et suppression de compte, tous en POL-120 (<c>self</c>, ou
/// <c>self-or-guardian</c> pour les personnes à charge, contrôlé dans les gestionnaires). Distinct du contrôleur hérité <c>PatientsController</c> (personnel soignant), dont les routes ne changent pas.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/patients/me")]
[ServiceFilter(typeof(CancelPendingDeletionFilter))]
public sealed class MyPatientAccountController : ControllerBase
{
    /// <summary>Profil du patient connecté (<c>getMyPatientProfile</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(
        [FromServices] IQueryHandler<GetMyPatientProfileQuery, Result<PatientProfileResponse>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetMyPatientProfileQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Crée ou modifie son profil (<c>updateMyPatientProfile</c>) ; le téléphone est celui du compte (claim <c>phone_number</c>, à défaut le nom d'utilisateur), jamais celui du corps.</summary>
    [HttpPut]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(
        [FromServices] ICommandHandler<UpdateMyPatientProfileCommand, Result<PatientProfileResponse>> handler,
        [FromBody] PatientProfileRequest request,
        CancellationToken cancellationToken)
    {
        var accountPhone = User.FindFirst("phone_number")?.Value ?? User.FindFirst("preferred_username")?.Value;
        var channel = string.Equals(User.FindFirst("azp")?.Value, "healthy-patient-mobile", StringComparison.Ordinal) ? "app" : "web";
        var result = await handler.HandleAsync(
            new UpdateMyPatientProfileCommand(
                request.FirstName ?? string.Empty, request.LastName ?? string.Empty, request.DateOfBirth ?? default, request.Gender, request.Email,
                request.CommuneCode, request.Address, request.EmergencyContact, request.Coverages, accountPhone, channel),
            cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Personnes à ma charge (<c>listMyDependents</c>).</summary>
    [HttpGet("dependents")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(IReadOnlyList<PatientProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDependents(
        [FromServices] IQueryHandler<ListMyDependentsQuery, Result<IReadOnlyList<PatientProfileResponse>>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListMyDependentsQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Ajoute une personne à charge (<c>addDependent</c>).</summary>
    [HttpPost("dependents")]
    [Idempotent]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddDependent(
        [FromServices] ICommandHandler<AddDependentCommand, Result<PatientProfileResponse>> handler,
        [FromBody] DependentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new AddDependentCommand(
                request.FirstName ?? string.Empty, request.LastName ?? string.Empty, request.DateOfBirth ?? default, request.Gender,
                request.Relationship ?? string.Empty, request.LegalRepresentative),
            cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/patients/me/dependents/{result.Value.Id}", result.Value);
    }

    /// <summary>Modifie une personne à ma charge (<c>updateDependent</c>).</summary>
    [HttpPut("dependents/{dependentId:guid}")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDependent(
        [FromServices] ICommandHandler<UpdateDependentCommand, Result<PatientProfileResponse>> handler,
        Guid dependentId,
        [FromBody] DependentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateDependentCommand(
                dependentId, request.FirstName ?? string.Empty, request.LastName ?? string.Empty, request.DateOfBirth ?? default, request.Gender,
                request.Relationship ?? string.Empty, request.LegalRepresentative),
            cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Retire une personne de ma charge (<c>removeDependent</c>).</summary>
    [HttpDelete("dependents/{dependentId:guid}")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveDependent(
        [FromServices] ICommandHandler<RemoveDependentCommand, Result> handler, Guid dependentId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RemoveDependentCommand(dependentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }

    /// <summary>Ajoute un second responsable à une personne à ma charge (<c>addDependentGuardian</c>).</summary>
    [HttpPost("dependents/{dependentId:guid}/guardians")]
    [Idempotent]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddGuardian(
        [FromServices] ICommandHandler<AddDependentGuardianCommand, Result<PatientProfileResponse>> handler,
        Guid dependentId,
        [FromBody] DependentGuardianRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, request.Phone ?? string.Empty, request.LegalRepresentative), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/patients/me/dependents/{dependentId}", result.Value);
    }

    /// <summary>Mes favoris (<c>listMyFavorites</c>) ; un favori dont la fiche n'est plus publiée est renvoyé <c>available = false</c> (RG-028).</summary>
    [HttpGet("favorites")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(IReadOnlyList<FavoriteResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFavorites(
        [FromServices] IQueryHandler<ListMyFavoritesQuery, Result<IReadOnlyList<FavoriteResponse>>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListMyFavoritesQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Ajoute un favori (<c>addFavorite</c>) : 50 au plus, un seul par cible (RG-028).</summary>
    [HttpPost("favorites")]
    [Idempotent]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(FavoriteResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddFavorite(
        [FromServices] ICommandHandler<AddFavoriteCommand, Result<FavoriteResponse>> handler,
        [FromBody] FavoriteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AddFavoriteCommand(request.TargetId ?? Guid.Empty, request.TargetKind ?? string.Empty), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/patients/me/favorites/{result.Value.Id}", result.Value);
    }

    /// <summary>Retire un favori (<c>removeFavorite</c>).</summary>
    [HttpDelete("favorites/{favoriteId:guid}")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveFavorite(
        [FromServices] ICommandHandler<RemoveFavoriteCommand, Result> handler, Guid favoriteId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RemoveFavoriteCommand(favoriteId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }

    /// <summary>Demande la suppression de mon compte, effective après 30 jours (<c>requestAccountDeletion</c>).</summary>
    [HttpPost("deletion-request")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(DeletionRequestResponse), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> RequestDeletion(
        [FromServices] ICommandHandler<RequestAccountDeletionCommand, Result<DeletionRequestResponse>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RequestAccountDeletionCommand(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Accepted(result.Value);
    }
}
