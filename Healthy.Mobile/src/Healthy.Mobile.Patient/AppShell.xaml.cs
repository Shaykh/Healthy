namespace Healthy.Mobile.Patient;

/// <summary>Coque de l'application : onglets Compte, Accueil et Paramètres ; routes des écrans du compte patient.</summary>
public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("profile", typeof(Pages.ProfilePage));
        Routing.RegisterRoute("onboarding", typeof(Pages.OnboardingPage));
        Routing.RegisterRoute("dependents", typeof(Pages.DependentsPage));
        Routing.RegisterRoute("consents", typeof(Pages.ConsentsPage));
        Routing.RegisterRoute("deletion", typeof(Pages.AccountDeletionPage));
    }
}
