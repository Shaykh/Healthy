using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Une personne pour qui agir : soi-même ou un proche.</summary>
/// <param name="RealId">Identifiant du patient.</param>
/// <param name="Name">Prénom affiché.</param>
/// <param name="IsSelf">Vrai pour le titulaire du compte.</param>
/// <param name="CanEdit">Vrai si l'appelant peut modifier la fiche (lui-même, ou un proche dont il est représentant légal).</param>
public sealed record PersonChoice(Guid? RealId, string Name, bool IsSelf, bool CanEdit = true)
{
    /// <summary>Identifiant à envoyer au serveur : <see langword="null"/> pour soi-même (contrat <c>patientId</c>).</summary>
    public Guid? BookingPatientId => IsSelf ? null : RealId;
}

/// <summary>Titulaire puis proches.</summary>
public static class PersonChoices
{
    /// <summary>Charge les personnes ; l'échec du profil du titulaire est un échec, celui des proches laisse le titulaire seul.</summary>
    public static async Task<ApiResult<IReadOnlyList<PersonChoice>>> LoadAsync(IPatientAccountApi api)
    {
        var profile = await api.GetProfileAsync();
        if (!profile.IsSuccess)
        {
            return ApiResult<IReadOnlyList<PersonChoice>>.Failure(profile.Problem!);
        }

        var persons = new List<PersonChoice> { new(profile.Value!.Id, profile.Value.FirstName ?? string.Empty, true) };
        var dependents = await api.ListDependentsAsync();
        if (dependents.IsSuccess)
        {
            persons.AddRange((dependents.Value ?? []).Select(d => new PersonChoice(d.Id, d.FirstName ?? string.Empty, false, d.LegalRepresentative != false)));
        }

        return ApiResult<IReadOnlyList<PersonChoice>>.Success(persons);
    }

    /// <summary>Prénom de la personne d'un patient ; sans identifiant, le titulaire.</summary>
    public static string NameOf(this IReadOnlyList<PersonChoice> persons, Guid? patientId) =>
        persons.FirstOrDefault(p => patientId is null ? p.IsSelf : p.RealId == patientId)?.Name ?? string.Empty;
}
