namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Déclare la classification (<see cref="DataClassification"/>) d'un type d'événement d'intégration. <b>Obligatoire</b> sur chaque type
/// dérivé de <see cref="IntegrationEvent"/> : une règle d'architecture échoue sinon (décision D6). L'outbox en déduit le champ
/// <see cref="IntegrationEvent.DataClassification"/> à l'écriture.
/// </summary>
/// <param name="classification">Classification de l'événement ; la valeur la plus sensible de son contenu.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class EventClassificationAttribute(DataClassification classification) : Attribute
{
    /// <summary>Classification déclarée.</summary>
    public DataClassification Classification { get; } = classification;
}
