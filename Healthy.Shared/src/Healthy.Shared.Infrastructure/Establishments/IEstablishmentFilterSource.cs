namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>
/// Source des valeurs lues par le filtre global EF Core (D11), implémentée par le <c>DbContext</c> du service : le modèle EF est construit une fois
/// par type de contexte et mis en cache ; le filtre doit donc lire ces propriétés <b>sur l'instance du contexte</b> (alimentées depuis
/// <c>IEstablishmentContext</c> à la construction) et non un objet extérieur, qui figerait l'établissement de la première requête.
/// </summary>
public interface IEstablishmentFilterSource
{
    /// <summary>Établissement actif au moment de la construction du contexte, ou <see langword="null"/>.</summary>
    Guid? CurrentEstablishmentId { get; }

    /// <summary>Patient actif au moment de la construction du contexte, ou <see langword="null"/>.</summary>
    Guid? CurrentPatientId { get; }
}
