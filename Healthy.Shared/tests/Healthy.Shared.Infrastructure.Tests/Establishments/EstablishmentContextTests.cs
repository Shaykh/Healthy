using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Establishments;

public sealed class EstablishmentContextTests
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();
    private static readonly Guid Patient = Guid.NewGuid();

    [Fact]
    public void Given_NoUse_When_Reading_Then_ContextIsAbsent()
    {
        var context = new EstablishmentContext();

        context.EstablishmentId.ShouldBeNull();
        context.PatientId.ShouldBeNull();
    }

    [Fact]
    public void Given_Use_When_Reading_Then_ValuesAreVisibleAndRestoredOnDispose()
    {
        var context = new EstablishmentContext();

        using (context.Use(EstablishmentA, Patient))
        {
            context.EstablishmentId.ShouldBe(EstablishmentA);
            context.PatientId.ShouldBe(Patient);
        }

        context.EstablishmentId.ShouldBeNull();
        context.PatientId.ShouldBeNull();
    }

    [Fact]
    public void Given_NestedUse_When_InnerDisposed_Then_OuterContextIsRestored()
    {
        var context = new EstablishmentContext();

        using (context.Use(EstablishmentA))
        {
            using (context.Use(EstablishmentB, Patient))
            {
                context.EstablishmentId.ShouldBe(EstablishmentB);
                context.PatientId.ShouldBe(Patient);
            }

            context.EstablishmentId.ShouldBe(EstablishmentA);
            context.PatientId.ShouldBeNull();
        }

        context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public void Given_NullEstablishmentInUse_When_Reading_Then_ContextIsExplicitlyAbsent()
    {
        var context = new EstablishmentContext();

        using (context.Use(EstablishmentA))
        using (context.Use(null))
        {
            context.EstablishmentId.ShouldBeNull();
        }
    }

    [Fact]
    public void Given_ScopeDisposedTwice_When_Disposing_Then_SecondDisposeIsNoOp()
    {
        var context = new EstablishmentContext();
        using var outer = context.Use(EstablishmentA);
        var inner = context.Use(EstablishmentB);

        inner.Dispose();
        context.EstablishmentId.ShouldBe(EstablishmentA);

        inner.Dispose();
        context.EstablishmentId.ShouldBe(EstablishmentA);
    }

    [Fact]
    public async Task Given_ConcurrentFlows_When_EachUsesItsOwnEstablishment_Then_ContextsDoNotLeak()
    {
        var context = new EstablishmentContext();
        var gate = new TaskCompletionSource();

        async Task<Guid?> Run(Guid establishment)
        {
            using (context.Use(establishment))
            {
                await gate.Task;
                await Task.Yield();
                return context.EstablishmentId;
            }
        }

        var first = Run(EstablishmentA);
        var second = Run(EstablishmentB);
        gate.SetResult();

        (await first).ShouldBe(EstablishmentA);
        (await second).ShouldBe(EstablishmentB);
        context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public void Given_Registration_When_Resolving_Then_ContextAndAccessorShareTheSameInstance()
    {
        var services = new ServiceCollection();
        services.AddEstablishmentContextInfrastructure();
        using var provider = services.BuildServiceProvider();

        var read = provider.GetService(typeof(Healthy.Shared.Application.Establishments.IEstablishmentContext));
        var write = provider.GetService(typeof(Healthy.Shared.Application.Establishments.IEstablishmentContextAccessor));

        read.ShouldNotBeNull();
        read.ShouldBeSameAs(write);
        provider.GetService(typeof(EstablishmentRlsConnectionInterceptor)).ShouldNotBeNull();
    }
}
