// Types écrits uniquement pour prouver que les règles d'architecture échouent sur une violation.
// Chaque cas vit dans son propre espace de noms (Faulty.<Cas>.<Couche>) : les règles filtrent par espace de noms,
// et cette assembly de tests n'est jamais passée aux règles appliquées aux vrais services.
#pragma warning disable CS9113, CS0414 // Paramètre ou champ non lu : la dépendance seule compte pour les règles.

using FluentValidation;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using MediatR;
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
        public async Task<Result> Handle(CleanCommand request, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return Result.Success();
        }
    }

    public sealed record CleanQuery : IQuery<int>;

    public sealed class CleanQueryValidator : AbstractValidator<CleanQuery>;

    public sealed class CleanQueryHandler : IQueryHandler<CleanQuery, int>
    {
        public Task<int> Handle(CleanQuery request, CancellationToken cancellationToken) => Task.FromResult(1);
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
        private readonly IMediator? _mediator = null;
    }

    public sealed class DomainDependsOnEntityFramework
    {
        private readonly DbContext? _context = null;
    }

    public sealed class DomainDependsOnOtherService
    {
        private readonly OtherService.OtherServiceMarker? _marker = null;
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

namespace Healthy.Shared.ArchitectureTests.Faulty.Messaging.Application.DomainEvents.Handlers
{
    public sealed class HandlerUsingMessagePublisher(IMessagePublisher publisher)
    {
        private readonly IMessagePublisher _publisher = publisher;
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

    public sealed record QueryWithoutValidator : IQuery<int>;

    // 5.A.6 : validateur mal nommé (la commande est validée, 5.A.5 est respectée pour elle).
    public sealed record ValidatedCommand : ICommand;

    public sealed class ValidatedCommandChecker : AbstractValidator<ValidatedCommand>;

    // 5.A.6 : gestionnaire mal nommé.
    public sealed class ValidatedCommandRunner : ICommandHandler<ValidatedCommand>
    {
        public Task<Result> Handle(ValidatedCommand request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    // 5.A.6 : gestionnaire non scellé.
    public class UnsealedQueryHandler : IQueryHandler<QueryWithoutValidator, int>
    {
        public Task<int> Handle(QueryWithoutValidator request, CancellationToken cancellationToken) => Task.FromResult(1);
    }
}
