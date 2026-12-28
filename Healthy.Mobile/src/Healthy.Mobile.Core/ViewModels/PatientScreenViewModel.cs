using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Socle des écrans du compte patient : chargement, occupation, message d'erreur ou de succès (clés de ressource que la page traduit).
/// Les messages restent visibles en haut de l'écran, sans défilement (leçon RCT-12-05).
/// </summary>
public abstract partial class PatientScreenViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorKey = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuccess))]
    private string _successKey = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>Vrai si une erreur est à afficher.</summary>
    public bool HasError => ErrorKey.Length > 0;

    /// <summary>Vrai si un message de succès est à afficher.</summary>
    public bool HasSuccess => SuccessKey.Length > 0;

    /// <summary>Efface les messages avant une nouvelle action.</summary>
    protected virtual void ClearMessages()
    {
        ErrorKey = string.Empty;
        SuccessKey = string.Empty;
    }

    /// <summary>Affiche l'erreur d'un problème de la plateforme (message traduit par son code stable).</summary>
    protected void Fail(ApiProblem problem)
    {
        SuccessKey = string.Empty;
        ErrorKey = ErrorKeys.For(problem);
    }

    /// <summary>Affiche une erreur de saisie propre à l'application.</summary>
    protected void FailWith(string key)
    {
        SuccessKey = string.Empty;
        ErrorKey = key;
    }

    /// <summary>Affiche un succès.</summary>
    protected void Succeed(string key)
    {
        ErrorKey = string.Empty;
        SuccessKey = key;
    }
}
