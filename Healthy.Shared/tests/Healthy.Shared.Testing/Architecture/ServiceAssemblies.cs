using System.Reflection;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Décrit les assemblies d'un service et son préfixe d'espace de noms, paramètres des règles d'architecture.
/// </summary>
/// <param name="NamespacePrefix">Préfixe d'espace de noms du service (par exemple <c>Healthy.Patient</c>).</param>
/// <param name="Domain">Assembly de la couche Domain.</param>
/// <param name="Application">Assembly de la couche Application.</param>
/// <param name="Infrastructure">Assembly de la couche Infrastructure.</param>
/// <param name="Api">Assembly de la couche Api.</param>
/// <param name="HasDomainEvents">
/// Indique que le service publie des événements de domaine (tous sauf Notification) : la règle 5.A.4 exige alors
/// au moins un handler dans <c>DomainEvents.Handlers</c> (non-vacuité).
/// </param>
public sealed record ServiceAssemblies(
    string NamespacePrefix,
    Assembly Domain,
    Assembly Application,
    Assembly Infrastructure,
    Assembly Api,
    bool HasDomainEvents = true)
{
    /// <summary>Préfixes d'espace de noms des 9 services de la plateforme (Directory et Compliance ajoutés par la revue REV-12-004 de l'itération 12).</summary>
    public static IReadOnlyList<string> AllServicePrefixes { get; } =
    [
        "Healthy.Patient",
        "Healthy.Staff",
        "Healthy.Appointment",
        "Healthy.Billing",
        "Healthy.Inventory",
        "Healthy.MedicalRecords",
        "Healthy.Notification",
        "Healthy.Directory",
        "Healthy.Compliance",
    ];

    /// <summary>Espace de noms de la couche Domain du service.</summary>
    public string DomainNamespace => $"{NamespacePrefix}.Domain";

    /// <summary>Espace de noms de la couche Application du service.</summary>
    public string ApplicationNamespace => $"{NamespacePrefix}.Application";

    /// <summary>Espace de noms de la couche Infrastructure du service.</summary>
    public string InfrastructureNamespace => $"{NamespacePrefix}.Infrastructure";

    /// <summary>Espace de noms de la couche Api du service.</summary>
    public string ApiNamespace => $"{NamespacePrefix}.Api";

    /// <summary>Espace de noms des handlers d'événements de domaine (règle 5.A.4, décision D6).</summary>
    public string DomainEventHandlersNamespace => $"{ApplicationNamespace}.DomainEvents.Handlers";

    /// <summary>Préfixes des 8 autres services (règle 5.A.3).</summary>
    public IReadOnlyList<string> OtherServicePrefixes =>
        AllServicePrefixes.Where(p => p != NamespacePrefix).ToList();
}
