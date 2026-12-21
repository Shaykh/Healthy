namespace Healthy.Mobile.Core;

/// <summary>
/// Hôte de la pile de développement vu par l'application compilée en Debug (adresses par défaut de la Gateway, de Keycloak et du web patient).
/// Par défaut <c>10.0.2.2</c>, l'hôte de l'émulateur Android ; avec <c>-p:HealthyDevHost=localhost</c>, <c>localhost</c>, pour un téléphone branché en USB
/// dont les ports 5160, 8080 et 4201 sont redirigés vers le poste par <c>adb reverse</c> (voir README de Healthy.Mobile). Sans effet en Release.
/// </summary>
public static class DevelopmentHost
{
#if HEALTHY_DEV_HOST_LOCALHOST
    /// <summary>Le poste vu par un téléphone branché en USB (<c>adb reverse</c>).</summary>
    public const string Name = "localhost";
#else
    /// <summary>Le poste vu par l'émulateur Android.</summary>
    public const string Name = "10.0.2.2";
#endif
}
