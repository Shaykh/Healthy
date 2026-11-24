using Healthy.Shared.Application.Behaviors;
using Healthy.Shared.Domain.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Characterization;

/// <summary>
/// Variante MediatR des tests de caractérisation : le pipeline est configuré exactement comme dans
/// <c>DependencyInjection.cs</c> des couches Application des services (<c>AddMediatR</c> puis les trois behaviors
/// Logging, Validation, ApplicationRetry dans cet ordre) et les messages sont envoyés par <see cref="ISender"/>.
/// Cette variante est retirée à la fin de l'itération 05, avec MediatR.
/// </summary>
public sealed class MediatRPipelineCharacterizationTests : PipelineCharacterizationTests
{
    protected override void ConfigurePipeline(IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(MediatRPipelineCharacterizationTests).Assembly);
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ApplicationRetryBehavior<,>));
        });
    }

    protected override Task<Result> SendCommandAsync(
        IServiceProvider provider, CharacterizationCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ISender>().Send(command, cancellationToken);

    protected override Task<Result<string>> SendValueCommandAsync(
        IServiceProvider provider, CharacterizationValueCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ISender>().Send(command, cancellationToken);

    protected override Task<Result<string>> SendUnvalidatedCommandAsync(
        IServiceProvider provider, CharacterizationUnvalidatedCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ISender>().Send(command, cancellationToken);

    protected override Task<Result<string>> SendQueryAsync(
        IServiceProvider provider, CharacterizationQuery query, CancellationToken cancellationToken)
        => provider.GetRequiredService<ISender>().Send(query, cancellationToken);

    /// <summary>
    /// Écart accepté D11, côté MediatR : la catégorie de log est celle de <c>LoggingBehavior&lt;,&gt;</c>.
    /// La variante à décorateurs aura sa propre assertion (<c>Logging...HandlerDecorator&lt;,&gt;</c>).
    /// </summary>
    [Fact]
    public async Task Given_MediatRPipeline_When_Sent_Then_LogCategoryIsLoggingBehavior()
    {
        using var harness = CreateHarness();

        await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        harness.PipelineLogs.Count.ShouldBe(2); // évite un test vide si plus aucun log n'est émis
        harness.PipelineLogs.ShouldAllBe(
            e => e.Category == "Healthy.Shared.Application.Behaviors.LoggingBehavior");
    }
}
