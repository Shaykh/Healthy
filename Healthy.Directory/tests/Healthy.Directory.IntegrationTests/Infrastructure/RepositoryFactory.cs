using Healthy.Directory.Domain.Repositories;
using Healthy.Directory.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Directory.IntegrationTests.Infrastructure;

/// <summary>Construit les dépôts (internes à l'infrastructure) au-dessus d'un contexte de test, par le conteneur de dépendances réel.</summary>
public sealed class RepositoryFactory(DirectoryDbContext context)
{
    /// <summary>Dépôt d'établissement lié à <c>context</c>.</summary>
    public IEstablishmentRepository Establishments()
    {
        var services = new ServiceCollection();
        services.AddSingleton(context);
        var infrastructure = typeof(DirectoryDbContext).Assembly;
        var implementation = infrastructure.GetType("Healthy.Directory.Infrastructure.Persistence.Repositories.EstablishmentRepository")!;
        return (IEstablishmentRepository)ActivatorUtilities.CreateInstance(services.BuildServiceProvider(), implementation);
    }
}
