using FluentValidation;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Characterization;

/// <summary>
/// Tests de caractérisation « boîte noire » du pipeline transverse des commandes et requêtes
/// (Logging -> Validation -> Retry -> handler), itération 05 (étape 4.1 du plan de travail).
/// La classe de base ne connaît aucune technologie de médiation : chaque variante (behaviors du médiateur
/// aujourd'hui, décorateurs ensuite) fournit seulement la configuration du pipeline et les méthodes d'envoi.
/// Les mêmes assertions doivent rester vertes sur les deux variantes ; seul l'écart de catégorie de log (D11) est propre à chacune.
/// </summary>
public abstract class PipelineCharacterizationTests
{
    private const string CorrelationId = "corr-123";

    // Gabarits exacts : ils font partie du contrat de logs (requêtes Seq / Elasticsearch existantes), D11.
    private const string StartTemplate = "[START] {RequestName} {RequestId} {CorrelationId}";
    private const string EndTemplate = "[END] {RequestName} {RequestId} {CorrelationId} Completed in {ElapsedMilliseconds}ms";
    private const string ErrorTemplate = "[ERROR] {RequestName} {RequestId} {CorrelationId} Failed after {ElapsedMilliseconds}ms";

    /// <summary>Enregistre le mécanisme de médiation et ses étapes de pipeline, dans l'ordre des services.</summary>
    /// <param name="services">Conteneur déjà muni des dépendances communes (validateurs, retry, logs, sonde).</param>
    protected abstract void ConfigurePipeline(IServiceCollection services);

    /// <summary>Envoie une commande sans valeur de retour dans le pipeline.</summary>
    protected abstract Task<Result> SendCommandAsync(
        IServiceProvider provider, CharacterizationCommand command, CancellationToken cancellationToken);

    /// <summary>Envoie une commande avec valeur de retour dans le pipeline.</summary>
    protected abstract Task<Result<string>> SendValueCommandAsync(
        IServiceProvider provider, CharacterizationValueCommand command, CancellationToken cancellationToken);

    /// <summary>Envoie une commande dépourvue de validateur dans le pipeline.</summary>
    protected abstract Task<Result<string>> SendUnvalidatedCommandAsync(
        IServiceProvider provider, CharacterizationUnvalidatedCommand command, CancellationToken cancellationToken);

    /// <summary>Envoie une requête dans le pipeline.</summary>
    protected abstract Task<Result<string>> SendQueryAsync(
        IServiceProvider provider, CharacterizationQuery query, CancellationToken cancellationToken);

    /// <summary>Conteneur de test avec la sonde des handlers et les journaux capturés.</summary>
    protected sealed class Harness(ServiceProvider root) : IDisposable
    {
        private readonly IServiceScope _scope = root.CreateScope();

        public IServiceProvider Provider => _scope.ServiceProvider;

        public HandlerProbe Probe => root.GetRequiredService<HandlerProbe>();

        public CapturingLoggerProvider Logs => root.GetRequiredService<CapturingLoggerProvider>();

        /// <summary>Entrées du pipeline : celles dont le gabarit commence par [START], [END] ou [ERROR].</summary>
        public IReadOnlyList<CapturedLog> PipelineLogs => [.. Logs.Entries.Where(e =>
            e.Template.StartsWith("[START]", StringComparison.Ordinal)
            || e.Template.StartsWith("[END]", StringComparison.Ordinal)
            || e.Template.StartsWith("[ERROR]", StringComparison.Ordinal))];

        public void Dispose()
        {
            _scope.Dispose();
            root.Dispose();
        }
    }

    /// <summary>Construit le conteneur : dépendances communes, puis pipeline de la variante testée.</summary>
    protected Harness CreateHarness()
    {
        var services = new ServiceCollection();
        var logs = new CapturingLoggerProvider();

        services.AddSingleton(logs);
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<HandlerProbe>();

        var correlation = new Mock<ICorrelationIdProvider>();
        correlation.Setup(x => x.GetCorrelationId()).Returns(CorrelationId);
        services.AddSingleton(correlation.Object);

        services.AddSingleton<IValidator<CharacterizationCommand>, CharacterizationCommandValidator>();
        services.AddSingleton<IValidator<CharacterizationValueCommand>, CharacterizationValueCommandValidator>();
        services.AddSingleton<IValidator<CharacterizationQuery>, CharacterizationQueryValidator>();

        // Retry réel (3 tentatives après la première, comme par défaut) avec un délai minimal pour garder les tests rapides.
        services.AddSingleton<IOptions<ApplicationRetryOptions>>(
            Options.Create(new ApplicationRetryOptions { MaxRetryAttempts = 3, InitialDelayMs = 1 }));
        services.AddSingleton<IApplicationRetryPipeline, ApplicationRetryPipeline>();

        ConfigurePipeline(services);
        return new Harness(services.BuildServiceProvider());
    }

    // ---------------------------------------------------------------- Chemin nominal

    [Fact]
    public async Task Given_ValidCommand_When_Sent_Then_HandlerIsCalledOnceAndResultIsSuccess()
    {
        using var harness = CreateHarness();

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        harness.Probe.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ValidValueCommand_When_Sent_Then_ReturnsHandlerValue()
    {
        using var harness = CreateHarness();

        var result = await SendValueCommandAsync(harness.Provider, new CharacterizationValueCommand("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("handled:abc");
        harness.Probe.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ValidQuery_When_Sent_Then_ReturnsHandlerValue()
    {
        using var harness = CreateHarness();

        var result = await SendQueryAsync(harness.Provider, new CharacterizationQuery("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("handled:abc");
        harness.Probe.Calls.ShouldBe(1);
    }

    // ---------------------------------------------------------------- Validation

    [Fact]
    public async Task Given_InvalidCommand_When_Sent_Then_ReturnsValidationFailureWithJoinedMessagesAndHandlerNotCalled()
    {
        using var harness = CreateHarness();

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand(string.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldBe("Name is required; Name is too short");
        result.Error.ShouldBe(Error.Validation("Name is required; Name is too short"));
        harness.Probe.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_CommandWithSingleFailure_When_Sent_Then_MessageHasNoSeparator()
    {
        using var harness = CreateHarness();

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand("ab"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Error.Validation("Name is too short"));
        harness.Probe.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_InvalidValueCommand_When_Sent_Then_ReturnsTypedValidationFailureAndHandlerNotCalled()
    {
        using var harness = CreateHarness();

        var result = await SendValueCommandAsync(harness.Provider, new CharacterizationValueCommand(string.Empty), CancellationToken.None);

        result.ShouldBeOfType<Result<string>>();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Error.Validation("Name is required"));
        harness.Probe.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_InvalidQuery_When_Sent_Then_ReturnsTypedValidationFailureAndHandlerNotCalled()
    {
        using var harness = CreateHarness();

        var result = await SendQueryAsync(harness.Provider, new CharacterizationQuery(string.Empty), CancellationToken.None);

        result.ShouldBeOfType<Result<string>>();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Error.Validation("Name is required"));
        harness.Probe.Calls.ShouldBe(0);
    }

    // ---------------------------------------------------------------- Retry

    [Fact]
    public async Task Given_CommandWithTwoTransientFailures_When_Sent_Then_SucceedsOnThirdAttempt()
    {
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");
        harness.Probe.FailuresBeforeSuccess = 2;

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        harness.Probe.Calls.ShouldBe(3);
    }

    [Fact]
    public async Task Given_ValueCommandWithTwoTransientFailures_When_Sent_Then_SucceedsOnThirdAttemptWithValue()
    {
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");
        harness.Probe.FailuresBeforeSuccess = 2;

        var result = await SendValueCommandAsync(harness.Provider, new CharacterizationValueCommand("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("handled:abc");
        harness.Probe.Calls.ShouldBe(3);
    }

    [Fact]
    public async Task Given_CommandAlwaysTransientlyFailing_When_Sent_Then_GivesUpAfterFourCallsAndPropagates()
    {
        using var harness = CreateHarness();
        var transient = new TimeoutException("transient");
        harness.Probe.ExceptionToThrow = transient;

        var thrown = await Should.ThrowAsync<TimeoutException>(
            () => SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None));

        thrown.ShouldBeSameAs(transient);
        harness.Probe.Calls.ShouldBe(4); // 1 appel initial + 3 tentatives
    }

    [Fact]
    public async Task Given_QueryWithTransientFailure_When_Sent_Then_IsNotRetriedAndExceptionPropagates()
    {
        using var harness = CreateHarness();
        var transient = new TimeoutException("transient");
        harness.Probe.ExceptionToThrow = transient;
        harness.Probe.FailuresBeforeSuccess = 1;

        var thrown = await Should.ThrowAsync<TimeoutException>(
            () => SendQueryAsync(harness.Provider, new CharacterizationQuery("abc"), CancellationToken.None));

        thrown.ShouldBeSameAs(transient);
        harness.Probe.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_CommandWithNonTransientFailure_When_Sent_Then_IsNotRetriedAndExceptionPropagates()
    {
        using var harness = CreateHarness();
        var failure = new InvalidOperationException("permanent");
        harness.Probe.ExceptionToThrow = failure;
        harness.Probe.FailuresBeforeSuccess = 1;

        var thrown = await Should.ThrowAsync<InvalidOperationException>(
            () => SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None));

        thrown.ShouldBeSameAs(failure);
        harness.Probe.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_InvalidCommandAndTransientHandler_When_Sent_Then_NoAttemptIsMade()
    {
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand(string.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        harness.Probe.Calls.ShouldBe(0);
    }

    // ---------------------------------------------------------------- Logs

    [Fact]
    public async Task Given_SuccessfulCommand_When_Sent_Then_LogsStartThenEndWithStructuredProperties()
    {
        using var harness = CreateHarness();
        harness.Probe.Delay = TimeSpan.FromMilliseconds(30);

        await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        var start = logs[0];
        var end = logs[1];

        start.Template.ShouldBe(StartTemplate);
        start.Level.ShouldBe(LogLevel.Information);
        start.Exception.ShouldBeNull();
        start.Properties[LogPropertyNames.RequestName].ShouldBe(nameof(CharacterizationCommand));
        start.Properties[LogPropertyNames.CorrelationId].ShouldBe(CorrelationId);
        var requestId = start.Properties[LogPropertyNames.RequestId].ShouldBeOfType<string>();
        requestId.Length.ShouldBe(32); // Guid au format "N"
        start.Properties.ContainsKey(LogPropertyNames.ElapsedMilliseconds).ShouldBeFalse();
        start.Message.ShouldBe($"[START] {nameof(CharacterizationCommand)} {requestId} {CorrelationId}");

        end.Template.ShouldBe(EndTemplate);
        end.Level.ShouldBe(LogLevel.Information);
        end.Exception.ShouldBeNull();
        end.Properties[LogPropertyNames.RequestName].ShouldBe(nameof(CharacterizationCommand));
        end.Properties[LogPropertyNames.RequestId].ShouldBe(requestId);
        end.Properties[LogPropertyNames.CorrelationId].ShouldBe(CorrelationId);
        var elapsed = end.Properties[LogPropertyNames.ElapsedMilliseconds].ShouldBeOfType<long>();
        elapsed.ShouldBeGreaterThanOrEqualTo(20);
        end.Message.ShouldBe($"[END] {nameof(CharacterizationCommand)} {requestId} {CorrelationId} Completed in {elapsed}ms");
    }

    [Fact]
    public async Task Given_SuccessfulQuery_When_Sent_Then_LogsStartThenEndWithQueryName()
    {
        using var harness = CreateHarness();

        await SendQueryAsync(harness.Provider, new CharacterizationQuery("abc"), CancellationToken.None);

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(EndTemplate);
        logs[0].Properties[LogPropertyNames.RequestName].ShouldBe(nameof(CharacterizationQuery));
        logs[1].Properties[LogPropertyNames.RequestName].ShouldBe(nameof(CharacterizationQuery));
    }

    [Fact]
    public async Task Given_HandlerThrowing_When_Sent_Then_LogsStartThenErrorWithExceptionAndNoEnd()
    {
        using var harness = CreateHarness();
        var failure = new InvalidOperationException("permanent");
        harness.Probe.ExceptionToThrow = failure;

        await Should.ThrowAsync<InvalidOperationException>(
            () => SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None));

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        var error = logs[1];
        error.Template.ShouldBe(ErrorTemplate);
        error.Level.ShouldBe(LogLevel.Error);
        error.Exception.ShouldBeSameAs(failure);
        error.Properties[LogPropertyNames.RequestName].ShouldBe(nameof(CharacterizationCommand));
        error.Properties[LogPropertyNames.RequestId].ShouldBe(logs[0].Properties[LogPropertyNames.RequestId]);
        error.Properties[LogPropertyNames.CorrelationId].ShouldBe(CorrelationId);
        error.Properties[LogPropertyNames.ElapsedMilliseconds].ShouldBeOfType<long>();
        error.Message.ShouldStartWith($"[ERROR] {nameof(CharacterizationCommand)} {logs[0].Properties[LogPropertyNames.RequestId]} {CorrelationId} Failed after ");
        error.Message.ShouldEndWith("ms");
    }

    // ---------------------------------------------------------------- Ordre du pipeline (observable)

    [Fact]
    public async Task Given_InvalidCommand_When_Sent_Then_LoggingStillWrapsValidationWithStartAndEnd()
    {
        using var harness = CreateHarness();

        await SendCommandAsync(harness.Provider, new CharacterizationCommand(string.Empty), CancellationToken.None);

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(EndTemplate); // l'échec de validation est un Result, pas une exception
    }

    [Fact]
    public async Task Given_InvalidQuery_When_Sent_Then_LoggingStillWrapsValidationWithStartAndEnd()
    {
        using var harness = CreateHarness();

        await SendQueryAsync(harness.Provider, new CharacterizationQuery(string.Empty), CancellationToken.None);

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(EndTemplate);
    }

    [Fact]
    public async Task Given_CommandRetriedAfterTransientFailures_When_Sent_Then_LoggingWrapsRetryWithSingleStartAndEnd()
    {
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");
        harness.Probe.FailuresBeforeSuccess = 2;

        await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(EndTemplate);
        // Les deux tentatives échouées sont signalées par le pipeline de retry lui-même, à l'intérieur du logging.
        harness.Logs.Entries.Count(e => e.Level == LogLevel.Warning && e.Template.StartsWith("Application retry attempt", StringComparison.Ordinal))
            .ShouldBe(2);
    }

    [Fact]
    public async Task Given_CommandExhaustingRetries_When_Sent_Then_LoggingWrapsRetryWithSingleStartAndError()
    {
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");

        await Should.ThrowAsync<TimeoutException>(
            () => SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None));

        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(ErrorTemplate);
    }

    // ---------------------------------------------------------------- Chemins complémentaires

    [Fact]
    public async Task Given_CommandReturningBusinessFailure_When_Sent_Then_ResultIsReturnedUnchangedWithoutRetry()
    {
        using var harness = CreateHarness();
        var failure = Error.Conflict("business rule violated");
        harness.Probe.BusinessFailure = failure;

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(failure);
        harness.Probe.Calls.ShouldBe(1);
        var logs = harness.PipelineLogs;
        logs.Count.ShouldBe(2);
        logs[0].Template.ShouldBe(StartTemplate);
        logs[1].Template.ShouldBe(EndTemplate); // un échec métier est un Result : [END], jamais [ERROR]
        harness.Logs.Entries.ShouldNotContain(e => e.Template.StartsWith("Application retry attempt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_CommandWithoutValidator_When_Sent_Then_HandlerIsCalledOnceAndResultIsSuccess()
    {
        using var harness = CreateHarness();

        var result = await SendUnvalidatedCommandAsync(
            harness.Provider, new CharacterizationUnvalidatedCommand(string.Empty), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("handled:");
        harness.Probe.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce()
    {
        // Validation est externe à Retry : les validateurs ne sont pas rejoués à chaque tentative.
        using var harness = CreateHarness();
        harness.Probe.ExceptionToThrow = new TimeoutException("transient");
        harness.Probe.FailuresBeforeSuccess = 2;

        var result = await SendCommandAsync(harness.Provider, new CharacterizationCommand("abc"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        harness.Probe.Calls.ShouldBe(3);
        harness.Probe.ValidationCalls.ShouldBe(1);
    }
}
