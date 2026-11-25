// Types écrits uniquement pour prouver que les règles d'architecture échouent sur une violation.
// Chaque cas vit dans son propre espace de noms (Faulty.<Cas>.<Couche>) : les tests des règles restreignent la règle à
// l'espace de noms du cas (restrictToLayerNamespace: true) ou s'appuient sur ces espaces de noms distincts ; cette
// assembly de tests n'est jamais passée aux règles appliquées aux vrais services.
#pragma warning disable CS9113, CS0414 // Paramètre ou champ non lu : la dépendance seule compte pour les règles.

using FluentValidation;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.ArchitectureTests.Faulty.Clean.Domain
{
    public sealed class CleanDomainMarker;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Clean.Infrastructure
{
    public sealed class CleanInfrastructureMarker;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Clean.Api
{
    public sealed class CleanApiMarker;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Clean.Application
{
    public sealed record CleanCommand : ICommand;

    public sealed class CleanCommandValidator : AbstractValidator<CleanCommand>;

    public sealed class CleanCommandHandler : ICommandHandler<CleanCommand>
    {
        // Méthode asynchrone : génère une machine d'état imbriquée, exclue des règles (D7).
        public async Task<Result> HandleAsync(CleanCommand command, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return Result.Success();
        }
    }

    public sealed record CleanQuery : IQuery<Result<int>>;

    public sealed class CleanQueryValidator : AbstractValidator<CleanQuery>;

    public sealed class CleanQueryHandler : IQueryHandler<CleanQuery, Result<int>>
    {
        public Task<Result<int>> HandleAsync(CleanQuery query, CancellationToken cancellationToken) => Task.FromResult(Result.Success(1));
    }

    // Commande à résultat (ICommand<T>) et gestionnaire d'arité 2 (ICommandHandler<,>), conformes aux conventions.
    public sealed record CleanResultCommand : ICommand<Result<int>>;

    public sealed class CleanResultCommandValidator : AbstractValidator<CleanResultCommand>;

    public sealed class CleanResultCommandHandler : ICommandHandler<CleanResultCommand, Result<int>>
    {
        public Task<Result<int>> HandleAsync(CleanResultCommand command, CancellationToken cancellationToken) => Task.FromResult(Result.Success(1));
    }

    // Commande imbriquée avec son validateur imbriqué : doit compter pour 5.A.5 (REV-04-002).
    public static class CleanFeature
    {
        public sealed record NestedValidatedCommand : ICommand;

        public sealed class NestedValidatedCommandValidator : AbstractValidator<NestedValidatedCommand>;
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Clean.Application.DomainEvents.Handlers
{
    public sealed class CleanOutboxEventHandler(IOutboxWriter outboxWriter)
    {
        private readonly IOutboxWriter _outboxWriter = outboxWriter;
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Layering.Domain
{
    public sealed class DomainDependsOnApplication
    {
        private readonly Application.ApplicationMarker? _marker = null;
    }

    public sealed class DomainDependsOnMediatR
    {
        private readonly global::MediatR.IMediator? _mediator = null;
    }

    public sealed class DomainDependsOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }

    public sealed class DomainDependsOnOtherService
    {
        private readonly OtherService.OtherServiceMarker? _marker = null;
    }

    public sealed class DomainDependsOnInfrastructure
    {
        private readonly Infrastructure.InfrastructureMarker? _marker = null;
    }

    public sealed class DomainDependsOnApi
    {
        private readonly Api.ApiMarker? _marker = null;
    }

    public sealed class DomainDependsOnSharedApplication
    {
        private readonly global::Healthy.Shared.Application.Common.IMessagePublisher? _publisher = null;
    }

    public sealed class DomainDependsOnSharedInfrastructure
    {
        private readonly global::Healthy.Shared.Infrastructure.CorrelationId.CorrelationIdAccessor? _accessor = null;
    }

    public sealed class DomainDependsOnSharedWeb
    {
        // Seules des classes statiques existent dans Healthy.Shared.Web : la référence passe par typeof.
        public Type Reference() => typeof(global::Healthy.Shared.Web.ErrorResultExtensions);
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Layering.Application
{
    public sealed class ApplicationMarker;

    public sealed class ApplicationDependsOnInfrastructure
    {
        private readonly Infrastructure.InfrastructureMarker? _marker = null;
    }

    public sealed class ApplicationDependsOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }

    public sealed class ApplicationDependsOnApi
    {
        private readonly Api.ApiMarker? _marker = null;
    }

    public sealed class ApplicationDependsOnSharedInfrastructure
    {
        private readonly global::Healthy.Shared.Infrastructure.CorrelationId.CorrelationIdAccessor? _accessor = null;
    }

    public sealed class ApplicationDependsOnSharedWeb
    {
        public Type Reference() => typeof(global::Healthy.Shared.Web.ErrorResultExtensions);
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Layering.Infrastructure
{
    public sealed class InfrastructureMarker;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Layering.Api
{
    public sealed class ApiMarker;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.OtherService
{
    public sealed class OtherServiceMarker;
}

// Types dont l'espace de noms n'appartient à aucune couche d'un service (REV-04-003) : ils ne sont vus que par les
// règles appliquées à l'assembly entière.
namespace Healthy.Shared.ArchitectureTests.Faulty.OutsideLayers
{
    public sealed class OutsideTypeDependingOnOtherService
    {
        private readonly OtherService.OtherServiceMarker? _marker = null;
    }

    // Dépend de EF Core, interdit à Domain (5.A.1) comme à Application (5.A.2) (REV-04-011).
    public sealed class OutsideTypeDependingOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }
}

// Cas des règles Shared (REV-04-006) : l'espace de noms de la règle est fixe, seule la liste interdite est testée.
namespace Healthy.Shared.ArchitectureTests.Faulty.SharedDomain
{
    public sealed class SharedDomainDependsOnApplication
    {
        private readonly global::Healthy.Shared.Application.Common.IMessagePublisher? _publisher = null;
    }

    public sealed class SharedDomainDependsOnInfrastructure
    {
        private readonly global::Healthy.Shared.Infrastructure.CorrelationId.CorrelationIdAccessor? _accessor = null;
    }

    public sealed class SharedDomainDependsOnWeb
    {
        public Type Reference() => typeof(global::Healthy.Shared.Web.ErrorResultExtensions);
    }

    public sealed class SharedDomainDependsOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }

    public sealed class SharedDomainDependsOnMediatR
    {
        private readonly global::MediatR.IMediator? _mediator = null;
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.SharedApplication
{
    public sealed class SharedApplicationDependsOnInfrastructure
    {
        private readonly global::Healthy.Shared.Infrastructure.CorrelationId.CorrelationIdAccessor? _accessor = null;
    }

    public sealed class SharedApplicationDependsOnWeb
    {
        public Type Reference() => typeof(global::Healthy.Shared.Web.ErrorResultExtensions);
    }

    public sealed class SharedApplicationDependsOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Messaging.Application.DomainEvents.Handlers
{
    public sealed class HandlerUsingMessagePublisher(IMessagePublisher publisher)
    {
        private readonly IMessagePublisher _publisher = publisher;
    }
}

// 5.A.4 : gestionnaire d'événement de domaine placé hors de DomainEvents.Handlers (REV-04-007).
namespace Healthy.Shared.ArchitectureTests.Faulty.Messaging.Application.Misplaced
{
    public sealed record MisplacedEvent(DateTime OccurredOn) : global::Healthy.Shared.Domain.Events.IDomainEvent;

    public sealed class MisplacedDomainEventHandler : IDomainEventHandler<MisplacedEvent>
    {
        public Task HandleAsync(MisplacedEvent domainEvent, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    // Second cas de placement (conservé de l'itération 05 : il prouvait la forme sans MediatR à côté de l'ancienne).
    public sealed class MisplacedCqrsDomainEventHandler : IDomainEventHandler<MisplacedEvent>
    {
        public Task HandleAsync(MisplacedEvent domainEvent, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

namespace Healthy.Shared.ArchitectureTests.Faulty.NoHandlers.Application
{
    public sealed class NotAHandler;
}

namespace Healthy.Shared.ArchitectureTests.Faulty.Conventions.Application
{
    // 5.A.5 : aucune validation associée.
    public sealed record CommandWithoutValidator : ICommand;

    public sealed record QueryWithoutValidator : IQuery<Result<int>>;

    // 5.A.6 : validateur mal nommé (la commande est validée, 5.A.5 est respectée pour elle).
    public sealed record ValidatedCommand : ICommand;

    public sealed class ValidatedCommandChecker : AbstractValidator<ValidatedCommand>;

    // 5.A.6 : gestionnaire mal nommé.
    public sealed class ValidatedCommandRunner : ICommandHandler<ValidatedCommand>
    {
        public Task<Result> HandleAsync(ValidatedCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    // 5.A.6 : gestionnaire non scellé.
    public class UnsealedQueryHandler : IQueryHandler<QueryWithoutValidator, Result<int>>
    {
        public Task<Result<int>> HandleAsync(QueryWithoutValidator query, CancellationToken cancellationToken) => Task.FromResult(Result.Success(1));
    }

    // 5.A.5 : commande à résultat (ICommand<T>) sans validateur.
    public sealed record ResultCommandWithoutValidator : ICommand<Result<int>>;

    // 5.A.5 : commande imbriquée sans validateur (REV-04-002).
    public static class NestedFeature
    {
        public sealed record NestedCommandWithoutValidator : ICommand;
    }

    // 5.A.6 : gestionnaire d'arité 2 (ICommandHandler<,>) mal nommé et non scellé.
    public class ResultCommandRunner : ICommandHandler<ResultCommandWithoutValidator, Result<int>>
    {
        public Task<Result<int>> HandleAsync(ResultCommandWithoutValidator command, CancellationToken cancellationToken) => Task.FromResult(Result.Success(1));
    }

    // Complétude (REV-04-004) : noms de commande, de requête et de gestionnaires sans aucune interface CQRS.
    public sealed record OrphanCommand;

    public sealed record OrphanQuery;

    public sealed class OrphanCommandHandler;

    public sealed class OrphanQueryHandler;
}

// Itération 05 : les interfaces de Healthy.Shared.Application.Cqrs sont vues par 5.A.5 et 5.A.6 (CqrsConventions.Default).
namespace Healthy.Shared.ArchitectureTests.Faulty.CqrsInterfaces.Application
{
    // 5.A.5 : aucune validation associée.
    public sealed record CqrsCommandWithoutValidator : ICommand;

    public sealed record CqrsQueryWithoutValidator : IQuery<Result<int>>;

    // 5.A.6 : gestionnaire de commande mal nommé et non scellé (forme à un paramètre, qui dérive de la forme à deux).
    public class CqrsCommandRunner : ICommandHandler<CqrsCommandWithoutValidator>
    {
        public Task<Result> HandleAsync(CqrsCommandWithoutValidator command, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    // 5.A.6 : gestionnaire de requête non scellé.
    public class UnsealedCqrsQueryHandler : IQueryHandler<CqrsQueryWithoutValidator, Result<int>>
    {
        public Task<Result<int>> HandleAsync(CqrsQueryWithoutValidator query, CancellationToken cancellationToken) => Task.FromResult(Result.Success(1));
    }
}
