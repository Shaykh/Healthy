using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Refus que le patient lève lui-même avant de réessayer : consentement (US-005 c1) ou profil incomplet (US-003 c1).</summary>
/// <param name="IsConsent">Vrai pour le consentement, faux pour le profil.</param>
/// <param name="MissingFieldKeys">Libellés (<c>profile.field.*</c>) des champs manquants ; vide : profil pas encore connu du service.</param>
/// <param name="DependentId">Proche concerné ; <see langword="null"/> pour le titulaire.</param>
/// <param name="CanEdit">Faux pour un aidant, qui ne peut pas modifier la fiche.</param>
public sealed record BookingRefusal(bool IsConsent, IReadOnlyList<string> MissingFieldKeys, Guid? DependentId = null, bool CanEdit = true);

/// <summary>Socle des écrans qui réservent, déplacent ou inscrivent : le refus de consentement ou de profil y est expliqué.</summary>
public abstract class BookingRefusalViewModel : PatientScreenViewModel
{
    private BookingRefusal? _refusal;

    /// <summary>Refus à expliquer, <see langword="null"/> sinon.</summary>
    public BookingRefusal? Refusal
    {
        get => _refusal;
        private set => SetProperty(ref _refusal, value);
    }

    /// <summary>Efface aussi le refus précédent.</summary>
    protected override void ClearMessages()
    {
        base.ClearMessages();
        Refusal = null;
    }

    /// <summary>
    /// Explique un refus de consentement ou de profil à la place du message d'erreur ; faux pour tout autre problème.
    /// <paramref name="person"/> : personne concernée par la demande, <see langword="null"/> pour le titulaire.
    /// </summary>
    protected bool Refuse(ApiProblem problem, PersonChoice? person = null)
    {
        var isConsent = problem.Code == "appointment.consent_required";
        if (!isConsent && problem.Code != "appointment.profile_incomplete")
        {
            return false;
        }

        var dependent = person is { IsSelf: false } ? person : null;
        Refusal = new BookingRefusal(
            isConsent,
            problem.MissingFields.Select(f => $"profile.field.{f}").ToList(),
            dependent?.RealId,
            dependent?.CanEdit ?? true);
        return true;
    }
}
