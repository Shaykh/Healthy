namespace Healthy.Compliance.Application.DTOs;

/// <summary>Texte de consentement en vigueur (contrat : <c>ConsentRequirement</c>).</summary>
/// <param name="Kind">Nature.</param>
/// <param name="Version">Version en vigueur.</param>
/// <param name="Required">Requis pour dépasser la recherche.</param>
/// <param name="Text">Texte affiché.</param>
public sealed record ConsentRequirementResponse(string Kind, string Version, bool Required, string Text);

/// <summary>Textes et versions en vigueur (contrat : <c>ConsentRequirements</c>).</summary>
/// <param name="Items">Un texte par nature.</param>
public sealed record ConsentRequirementsResponse(IReadOnlyList<ConsentRequirementResponse> Items);
