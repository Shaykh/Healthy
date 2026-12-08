#pragma warning disable ASP0026 // [Authorize] neutralisé par [AllowAnonymous] : cas volontaires de la fixture.

using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Web.Tests.Contracts.PolicyFixture;

// Contrôleurs de la fixture de PolicyCoverageTests (D10). Ils sont au premier niveau : ASP.NET Core ne découvre pas un contrôleur imbriqué.
// IgnoreApi : les autres tests de l'assembly découvrent ces contrôleurs (Swagger) ; les routes en double ne doivent pas casser leur document.
// Le contrat de la fixture est écrit dans PolicyCoverageTests (x-service: Fixture).

// Mutation de CT-11-013 : remplacer la politique d'une action de ce contrôleur par une autre (par exemple Policies.ManageEstablishment) fait échouer les tests qui l'utilisent.
[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class GoodController : ControllerBase
{
    [HttpGet("patient-self"), Authorize(Policy = Policies.PatientSelf)]
    public IActionResult PatientSelf() => Ok();

    [HttpGet("public"), AllowAnonymous]
    public IActionResult Public() => Ok();

    [HttpGet("agenda"), Authorize(Policy = Policies.ReadAgenda)]
    public IActionResult Agenda() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture/controller-level")]
[Authorize]
public sealed class ControllerLevelAuthorizeController : ControllerBase
{
    [HttpGet("/api/v1/fixture/patient-self"), Authorize(Policy = Policies.PatientSelf)]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class WrongPolicyController : ControllerBase
{
    [HttpGet("patient-self"), Authorize(Policy = Policies.ManageEstablishment)]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class NoPolicyController : ControllerBase
{
    [HttpGet("patient-self")]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class PlainAuthorizeController : ControllerBase
{
    [HttpGet("patient-self"), Authorize]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class LegacyPolicyController : ControllerBase
{
    [HttpGet("patient-self"), Authorize(Policy = Policies.RequireAdmin)]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class PublicWithoutAnonymousController : ControllerBase
{
    [HttpGet("public"), Authorize(Policy = Policies.Public)]
    public IActionResult Public() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class PublicWithoutPolicyController : ControllerBase
{
    [HttpGet("public"), AllowAnonymous]
    public IActionResult Public() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class AnonymousWithWrongPolicyController : ControllerBase
{
    [HttpGet("public"), AllowAnonymous, Authorize(Policy = Policies.ManageEstablishment)]
    public IActionResult Public() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class AnonymousOnProtectedRouteController : ControllerBase
{
    [HttpGet("patient-self"), AllowAnonymous, Authorize(Policy = Policies.PatientSelf)]
    public IActionResult PatientSelf() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class OtherServiceRouteController : ControllerBase
{
    [HttpGet("other-service"), Authorize(Policy = Policies.ManageEstablishment)]
    public IActionResult OtherService() => Ok();
}

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("api/v1/fixture")]
public sealed class OtherLegacyController : ControllerBase
{
    [HttpGet("agenda"), Authorize(Policy = Policies.RequireAdmin)]
    public IActionResult Agenda() => Ok();
}
