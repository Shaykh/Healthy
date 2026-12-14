namespace Healthy.Compliance.Application.DTOs;

/// <summary>Historique des consentements d'un patient (contrat : <c>Consents</c>).</summary>
/// <param name="PatientId">Patient concerné.</param>
/// <param name="ConsentsComplete">Vrai quand les consentements requis sont accordés pour la version en vigueur et non retirés (RG-009).</param>
/// <param name="Items">Historique, du plus récent au plus ancien.</param>
public sealed record ConsentsResponse(Guid PatientId, bool ConsentsComplete, IReadOnlyList<ConsentResponse> Items);
