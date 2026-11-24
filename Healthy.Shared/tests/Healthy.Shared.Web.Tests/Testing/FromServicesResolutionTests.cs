using Healthy.Shared.Testing.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit.Sdk;

namespace Healthy.Shared.Web.Tests.Testing;

/// <summary>
/// Tests du helper <see cref="FromServicesResolution"/> (D15) : succès, dépendance non enregistrée, forme à arité 1 non enregistrée, non-vacuité,
/// paramètres optionnels ignorés et action héritée d'un contrôleur abstrait (REV-05-022).
/// </summary>
public sealed class FromServicesResolutionTests
{
    public interface IRegisteredDependency;

    public sealed class RegisteredDependency : IRegisteredDependency;

    public interface IUnregisteredDependency;

    public interface IOpenHandler<in T>;

    public interface IOpenHandler<in T, TResult>;

    public sealed class GoodController : ControllerBase
    {
        public IActionResult Get([FromServices] IRegisteredDependency dependency) => Ok(dependency);

        [NonAction]
        public IActionResult Helper([FromServices] IUnregisteredDependency ignored) => Ok(ignored);
    }

    public sealed class UnregisteredController : ControllerBase
    {
        public IActionResult Get([FromServices] IUnregisteredDependency dependency) => Ok(dependency);
    }

    public sealed class ArityOneController : ControllerBase
    {
        public IActionResult Get([FromServices] IOpenHandler<string> handler) => Ok(handler);
    }

    public sealed class NoServiceController : ControllerBase
    {
        public IActionResult Get(Guid id) => Ok(id);
    }

    /// <summary>
    /// Paramètres <c>[FromServices]</c> optionnels (valeur par défaut, ou type de référence annoté nullable) : MVC les lie à
    /// <c>null</c> sans erreur depuis .NET 7, ils ne doivent donc pas être signalés (REV-05-022).
    /// </summary>
    public sealed class OptionalDependencyController : ControllerBase
    {
        public IActionResult WithDefault([FromServices] IRegisteredDependency required, [FromServices] IUnregisteredDependency? optional = null)
            => Ok(optional ?? (object)required);

        public IActionResult NullableWithoutDefault([FromServices] IUnregisteredDependency? optional) => Ok(optional);
    }

    /// <summary>Contrôleur abstrait dont l'action est héritée par <see cref="InheritingController"/> (REV-05-022).</summary>
    public abstract class InheritedActionControllerBase : ControllerBase
    {
        public IActionResult Inherited([FromServices] IUnregisteredDependency dependency) => Ok(dependency);
    }

    public sealed class InheritingController : InheritedActionControllerBase;

    private sealed class OpenHandler : IOpenHandler<string, string>;

    private static ServiceProvider Provider()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRegisteredDependency, RegisteredDependency>();
        services.AddScoped<IOpenHandler<string, string>>(_ => new OpenHandler());
        return services.BuildServiceProvider();
    }

    private static FromServicesResolutionResult Verify<TController>() =>
        FromServicesResolution.Verify(Provider(), [typeof(TController).Assembly], t => t == typeof(TController));

    [Fact]
    public void Given_ResolvableFromServicesParameter_When_Verifying_Then_Succeeds()
    {
        var result = Verify<GoodController>();

        result.IsSuccessful.ShouldBeTrue();
        result.ParametersChecked.ShouldBe(1); // l'action marquée [NonAction] est ignorée
        Should.NotThrow(result.ThrowIfFailed);
    }

    [Fact]
    public void Given_UnregisteredFromServicesDependency_When_Verifying_Then_FailsWithExplicitMessage()
    {
        var result = Verify<UnregisteredController>();

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Single().ShouldContain("UnregisteredController.Get");
        result.Failures.Single().ShouldContain("IUnregisteredDependency");
        result.Failures.Single().ShouldContain("is not registered");
        Should.Throw<XunitException>(result.ThrowIfFailed).Message.ShouldContain("IUnregisteredDependency");
    }

    [Fact]
    public void Given_HandlerInjectedWithOneTypeArgumentWhileRegisteredWithTwo_When_Verifying_Then_Fails()
    {
        var result = Verify<ArityOneController>();

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Single().ShouldContain("ArityOneController.Get");
    }

    [Fact]
    public void Given_NoFromServicesParameterAnywhere_When_Verifying_Then_FailsAsVacuous()
    {
        var result = Verify<NoServiceController>();

        result.ParametersChecked.ShouldBe(0);
        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Single().ShouldContain("vacuous");
    }

    [Fact]
    public void Given_OptionalFromServicesParameters_When_Verifying_Then_TheyAreNotReported()
    {
        var result = Verify<OptionalDependencyController>();

        result.IsSuccessful.ShouldBeTrue();
        result.ParametersChecked.ShouldBe(1); // seul le paramètre obligatoire est vérifié
    }

    [Fact]
    public void Given_ActionInheritedFromAbstractController_When_Verifying_Then_ItIsChecked()
    {
        var result = Verify<InheritingController>();

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Single().ShouldContain("InheritingController.Inherited");
        result.Failures.Single().ShouldContain("is not registered");
    }

    [Fact]
    public void Given_AssemblyWithoutController_When_Verifying_Then_FailsAsVacuous()
    {
        var result = FromServicesResolution.Verify(Provider(), [typeof(string).Assembly]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Single().ShouldContain("vacuous");
    }
}
