using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using Shouldly;

namespace Healthy.Patient.Api.Tests.Controllers;

/// <summary>Le filtre des routes héritées ouvre la portée système le temps de l'action, avec le seul motif <c>LegacyStaffRoutes</c>, puis la referme même si l'action échoue.</summary>
public sealed class LegacyStaffSystemAccessFilterTests
{
    private readonly Mock<IPatientSystemAccess> _access = new();
    private readonly Mock<IDisposable> _scope = new();

    public LegacyStaffSystemAccessFilterTests() =>
        _access.Setup(a => a.Begin(PatientSystemReason.LegacyStaffRoutes)).Returns(_scope.Object);

    private Task RunAsync(Func<Task> action)
    {
        var context = new ActionExecutingContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [], new Dictionary<string, object?>(), new object());
        return new LegacyStaffSystemAccessFilter(_access.Object).OnActionExecutionAsync(
            context,
            async () =>
            {
                await action();
                return new ActionExecutedContext(context, [], new object());
            });
    }

    [Fact]
    public async Task Given_Action_When_Filtering_Then_ScopeIsOpenDuringTheActionAndClosedAfter()
    {
        var closedDuringAction = true;
        await RunAsync(() =>
        {
            closedDuringAction = _scope.Invocations.Any(i => i.Method.Name == nameof(IDisposable.Dispose));
            return Task.CompletedTask;
        });

        closedDuringAction.ShouldBeFalse();
        _access.Verify(a => a.Begin(PatientSystemReason.LegacyStaffRoutes), Times.Once);
        _access.Verify(a => a.Begin(It.Is<PatientSystemReason>(r => r != PatientSystemReason.LegacyStaffRoutes)), Times.Never);
        _scope.Verify(s => s.Dispose(), Times.Once);
    }

    [Fact]
    public async Task Given_FailingAction_When_Filtering_Then_ScopeIsStillClosed()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(() => throw new InvalidOperationException("boom")));

        _scope.Verify(s => s.Dispose(), Times.Once);
    }
}
