// Faux type portant l'espace de noms MediatR, pour prouver que les règles 5.A.1, 5.A.7 et les règles de Shared
// interdisent toute dépendance à MediatR. NetArchTest compare les espaces de noms, pas les assemblies : le package
// MediatR n'est donc plus référencé, et les types fautifs (DomainDependsOnMediatR, SharedDomainDependsOnMediatR)
// dépendent de ce type comme ils dépendaient du vrai avant son retrait.
namespace MediatR
{
    public interface IMediator;
}
