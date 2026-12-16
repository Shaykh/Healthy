using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Redirection vers la fin d'inscription quand le compte connecté n'a pas terminé (profil absent ou consentements jamais accordés).</summary>
internal static class RegistrationRedirect
{
    /// <summary>Dirige vers l'étape d'inscription manquante ; renvoie vrai si une redirection a eu lieu.</summary>
    public static async Task<bool> GoIfIncompleteAsync(RegistrationGate gate)
    {
        switch (await gate.EvaluateAsync())
        {
            case RegistrationStage.NeedsProfile:
                await Shell.Current.GoToAsync("onboarding");
                return true;
            case RegistrationStage.NeedsConsents:
                await Shell.Current.GoToAsync("onboarding?step=consents");
                return true;
            default:
                return false;
        }
    }
}
