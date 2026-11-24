using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Characterization;

/// <summary>
/// Variante à décorateurs des tests de caractérisation : le pipeline est enregistré par
/// <see cref="CqrsServiceCollectionExtensions.AddCqrsHandlers"/> et les messages sont envoyés aux gestionnaires résolus
/// sous leur forme à deux paramètres de type. Les assertions de la classe de base ne sont pas modifiées ;
/// seule la catégorie de log (écart accepté D11) est propre à cette variante.
/// </summary>
public sealed class DecoratorPipelineCharacterizationTests : PipelineCharacterizationTests
{
    protected override void ConfigurePipeline(IServiceCollection services)
    {
        services.AddCqrsHandlers(typeof(DecoratorPipelineCharacterizationTests).Assembly);
    }

    protected override Task<Result> SendCommandAsync(
        IServiceProvider provider, CharacterizationCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ICommandHandler<CharacterizationCommand, Result>>().HandleAsync(command, cancellationToken);

    protected override Task<Result<string>> SendValueCommandAsync(
        IServiceProvider provider, CharacterizationValueCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ICommandHandler<CharacterizationValueCommand, Result<string>>>().HandleAsync(command, cancellationToken);

    protected override Task<Result<string>> SendUnvalidatedCommandAsync(
        IServiceProvider provider, CharacterizationUnvalidatedCommand command, CancellationToken cancellationToken)
        => provider.GetRequiredService<ICommandHandler<CharacterizationUnvalidatedCommand, Result<string>>>().HandleAsync(command, cancellationToken);

    protected override Task<Result<string>> SendQueryAsync(
        IServiceProvider provider, CharacterizationQuery query, CancellationToken cancellationToken)
        => provider.GetRequiredService<IQueryHandler<CharacterizationQuery, Result<string>>>().HandleAsync(query, cancellationToken);

    /// <summary>Écart accepté D11, côté décorateurs : la catégorie de log est celle du décorateur de commande.</summary>
    [Fact]
    public async Task Given_DecoratorPipeline_When_CommandSent_Then_LogCategoryIsLoggingCommandHandlerDecorator()
    {
        using var harness = CreateHarness();

        await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        harness.PipelineLogs.Count.ShouldBe(2); // évite un test vide si plus aucun log n'est émis
        harness.PipelineLogs.ShouldAllBe(
            e => e.Category == "Healthy.Shared.Application.Cqrs.Decorators.LoggingCommandHandlerDecorator");
    }

    /// <summary>Écart accepté D11, côté décorateurs : la catégorie de log est celle du décorateur de requête.</summary>
    [Fact]
    public async Task Given_DecoratorPipeline_When_QuerySent_Then_LogCategoryIsLoggingQueryHandlerDecorator()
    {
        using var harness = CreateHarness();

        await SendQueryAsync(harness.Provider, new CharacterizationQuery("abc"), CancellationToken.None);

        harness.PipelineLogs.Count.ShouldBe(2);
        harness.PipelineLogs.ShouldAllBe(
            e => e.Category == "Healthy.Shared.Application.Cqrs.Decorators.LoggingQueryHandlerDecorator");
    }
}
