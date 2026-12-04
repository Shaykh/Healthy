using System.Text.Json.Serialization;

namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Classification des données portées par un événement d'intégration (catalogue § 3.2 et § 6.1, décision D6).
/// Sérialisée en minuscules (<c>public</c>, <c>internal</c>, <c>personal</c>, <c>health</c>). Un événement <see cref="Health"/> ne contient que des identifiants.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataClassification>))]
public enum DataClassification
{
    /// <summary>Donnée publique.</summary>
    [JsonStringEnumMemberName("public")]
    Public = 0,

    /// <summary>Donnée interne à la plateforme, sans caractère personnel de patient (professionnels, stocks).</summary>
    [JsonStringEnumMemberName("internal")]
    Internal = 1,

    /// <summary>Donnée personnelle (identité, rendez-vous, facturation d'un patient).</summary>
    [JsonStringEnumMemberName("personal")]
    Personal = 2,

    /// <summary>Donnée de santé.</summary>
    [JsonStringEnumMemberName("health")]
    Health = 3
}
