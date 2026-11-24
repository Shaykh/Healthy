using FluentValidation;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;
using SharedCqrs = Healthy.Shared.Application.Cqrs;

namespace Healthy.Shared.Application.Tests.Characterization;

/// <summary>
/// Commande sans valeur de retour (<see cref="ICommand"/>, renvoie <see cref="Result"/>).
/// </summary>
/// <param name="Name">Valeur validée par <see cref="CharacterizationCommandValidator"/> (non vide).</param>
public sealed record CharacterizationCommand(string Name) : ICommand, SharedCqrs.ICommand;

/// <summary>
/// Commande avec valeur de retour (<see cref="ICommand{TResponse}"/>, renvoie <see cref="Result{T}"/>).
/// </summary>
/// <param name="Name">Valeur validée par <see cref="CharacterizationValueCommandValidator"/> (non vide).</param>
public sealed record CharacterizationValueCommand(string Name) : ICommand<Result<string>>, SharedCqrs.ICommand<Result<string>>;

/// <summary>
/// Requête (<see cref="IQuery{TResponse}"/>, renvoie <see cref="Result{T}"/>).
/// </summary>
/// <param name="Name">Valeur validée par <see cref="CharacterizationQueryValidator"/> (non vide).</param>
public sealed record CharacterizationQuery(string Name) : IQuery<Result<string>>, SharedCqrs.IQuery<Result<string>>;

/// <summary>
/// Commande sans validateur enregistré : le pipeline doit la transmettre au handler.
/// </summary>
/// <param name="Name">Valeur transmise au handler.</param>
public sealed record CharacterizationUnvalidatedCommand(string Name) : ICommand<Result<string>>, SharedCqrs.ICommand<Result<string>>;

/// <summary>
/// Validateur de <see cref="CharacterizationCommand"/> : deux règles pour produire deux messages à joindre.
/// Une règle supplémentaire, toujours satisfaite, compte chaque exécution de la validation (<see cref="HandlerProbe.ValidationCalls"/>).
/// </summary>
public sealed class CharacterizationCommandValidator : AbstractValidator<CharacterizationCommand>
{
    public CharacterizationCommandValidator(HandlerProbe probe)
    {
        RuleFor(x => x).Must(_ =>
        {
            probe.RecordValidation();
            return true;
        });
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
        RuleFor(x => x.Name).MinimumLength(3).WithMessage("Name is too short");
    }
}

/// <summary>
/// Validateur de <see cref="CharacterizationValueCommand"/>.
/// </summary>
public sealed class CharacterizationValueCommandValidator : AbstractValidator<CharacterizationValueCommand>
{
    public CharacterizationValueCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
    }
}

/// <summary>
/// Validateur de <see cref="CharacterizationQuery"/>.
/// </summary>
public sealed class CharacterizationQueryValidator : AbstractValidator<CharacterizationQuery>
{
    public CharacterizationQueryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required");
    }
}

/// <summary>
/// Sonde partagée par les handlers de test : compte les appels et pilote les exceptions levées.
/// Enregistrée en singleton dans le conteneur de chaque test.
/// </summary>
public sealed class HandlerProbe
{
    private int _calls;
    private int _validationCalls;

    /// <summary>Nombre d'appels reçus par les handlers.</summary>
    public int Calls => _calls;

    /// <summary>Nombre d'exécutions du validateur de <see cref="CharacterizationCommand"/>.</summary>
    public int ValidationCalls => _validationCalls;

    /// <summary>Compte une exécution de validation.</summary>
    public void RecordValidation() => Interlocked.Increment(ref _validationCalls);

    /// <summary>Échec métier renvoyé (sans exception) par les handlers ; <c>null</c> : succès.</summary>
    public Error? BusinessFailure { get; set; }

    /// <summary>Exception levée par les <see cref="FailuresBeforeSuccess"/> premiers appels ; <c>null</c> : aucun échec.</summary>
    public Exception? ExceptionToThrow { get; set; }

    /// <summary>Nombre d'appels qui lèvent <see cref="ExceptionToThrow"/> avant que le handler réussisse.</summary>
    public int FailuresBeforeSuccess { get; set; } = int.MaxValue;

    /// <summary>Durée simulée du traitement, pour observer <c>ElapsedMilliseconds</c>.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    /// <summary>Exécute le comportement piloté et renvoie la valeur de succès.</summary>
    public async Task<string> RunAsync(string name, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref _calls);
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (ExceptionToThrow is not null && call <= FailuresBeforeSuccess)
        {
            throw ExceptionToThrow;
        }

        return $"handled:{name}";
    }
}

/// <summary>Handler de <see cref="CharacterizationCommand"/> (arité 1, comme certains handlers des services).</summary>
public sealed class CharacterizationCommandHandler(HandlerProbe probe)
    : ICommandHandler<CharacterizationCommand>, SharedCqrs.ICommandHandler<CharacterizationCommand>
{
    public Task<Result> Handle(CharacterizationCommand request, CancellationToken cancellationToken)
        => HandleAsync(request, cancellationToken);

    public async Task<Result> HandleAsync(CharacterizationCommand command, CancellationToken cancellationToken)
    {
        await probe.RunAsync(command.Name, cancellationToken);
        return probe.BusinessFailure is { } failure ? Result.Failure(failure) : Result.Success();
    }
}

/// <summary>Handler de <see cref="CharacterizationUnvalidatedCommand"/> (arité 2, sans validateur).</summary>
public sealed class CharacterizationUnvalidatedCommandHandler(HandlerProbe probe)
    : ICommandHandler<CharacterizationUnvalidatedCommand, Result<string>>,
        SharedCqrs.ICommandHandler<CharacterizationUnvalidatedCommand, Result<string>>
{
    public Task<Result<string>> Handle(CharacterizationUnvalidatedCommand request, CancellationToken cancellationToken)
        => HandleAsync(request, cancellationToken);

    public async Task<Result<string>> HandleAsync(CharacterizationUnvalidatedCommand command, CancellationToken cancellationToken)
        => Result.Success(await probe.RunAsync(command.Name, cancellationToken));
}

/// <summary>Handler de <see cref="CharacterizationValueCommand"/> (arité 2).</summary>
public sealed class CharacterizationValueCommandHandler(HandlerProbe probe)
    : ICommandHandler<CharacterizationValueCommand, Result<string>>,
        SharedCqrs.ICommandHandler<CharacterizationValueCommand, Result<string>>
{
    public Task<Result<string>> Handle(CharacterizationValueCommand request, CancellationToken cancellationToken)
        => HandleAsync(request, cancellationToken);

    public async Task<Result<string>> HandleAsync(CharacterizationValueCommand command, CancellationToken cancellationToken)
        => Result.Success(await probe.RunAsync(command.Name, cancellationToken));
}

/// <summary>Handler de <see cref="CharacterizationQuery"/>.</summary>
public sealed class CharacterizationQueryHandler(HandlerProbe probe)
    : IQueryHandler<CharacterizationQuery, Result<string>>,
        SharedCqrs.IQueryHandler<CharacterizationQuery, Result<string>>
{
    public Task<Result<string>> Handle(CharacterizationQuery request, CancellationToken cancellationToken)
        => HandleAsync(request, cancellationToken);

    public async Task<Result<string>> HandleAsync(CharacterizationQuery query, CancellationToken cancellationToken)
        => Result.Success(await probe.RunAsync(query.Name, cancellationToken));
}

/// <summary>Entrée de journal capturée par <see cref="CapturingLoggerProvider"/>.</summary>
/// <param name="Category">Catégorie du logger émetteur.</param>
/// <param name="Level">Niveau de journalisation.</param>
/// <param name="Template">Gabarit d'origine du message (<c>{OriginalFormat}</c>).</param>
/// <param name="Message">Message formaté.</param>
/// <param name="Properties">Propriétés structurées du gabarit.</param>
/// <param name="Exception">Exception associée, le cas échéant.</param>
public sealed record CapturedLog(
    string Category,
    LogLevel Level,
    string Template,
    string Message,
    IReadOnlyDictionary<string, object?> Properties,
    Exception? Exception);

/// <summary>Fournisseur de journalisation qui conserve en mémoire toutes les entrées reçues.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly List<CapturedLog> _entries = [];

    /// <summary>Copie des entrées capturées, dans l'ordre d'émission.</summary>
    public IReadOnlyList<CapturedLog> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, this);

    public void Dispose()
    {
    }

    private void Add(CapturedLog entry)
    {
        lock (_entries)
        {
            _entries.Add(entry);
        }
    }

    private sealed class CapturingLogger(string category, CapturingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>();
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var pair in pairs)
                {
                    properties[pair.Key] = pair.Value;
                }
            }

            var template = properties.TryGetValue("{OriginalFormat}", out var format) ? format?.ToString() ?? string.Empty : string.Empty;
            owner.Add(new CapturedLog(category, logLevel, template, formatter(state, exception), properties, exception));
        }
    }
}
