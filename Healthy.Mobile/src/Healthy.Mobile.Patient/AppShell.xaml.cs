namespace Healthy.Mobile.Patient;

/// <summary>Coque de l'application : onglets Recherche, Favoris, Compte, Accueil et Paramètres ; routes des écrans du compte patient.</summary>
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
        Routing.RegisterRoute("professional", typeof(Pages.ProfessionalPage));
        Routing.RegisterRoute("establishment", typeof(Pages.EstablishmentPage));
        Routing.RegisterRoute("coverage", typeof(Pages.CoveragePage));
    }
}
