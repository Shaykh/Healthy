using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Test de la catégorie <c>Seed</c> (jeu de données de recette, D13) : ignoré tant que <c>E2E__SeedEnabled=true</c> n'est pas posé, afin qu'aucun
/// <c>dotnet test</c> ordinaire ni le job <c>e2e</c> de la CI ne crée de données. Il se lance contre une Gateway choisie par <c>E2E__GatewayBaseUrl</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SeedFactAttribute : FactAttribute
{
    /// <summary>Variable d'environnement qui active la catégorie <c>Seed</c>.</summary>
    public const string SwitchName = "E2E__SeedEnabled";

    /// <summary>Crée l'attribut ; <see cref="FactAttribute.Skip"/> est renseigné sauf si le jeton d'activation vaut <c>true</c>.</summary>
    public SeedFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable(SwitchName), "true", StringComparison.OrdinalIgnoreCase))
            Skip = $"Seed category: set {SwitchName}=true to create the recette dataset (E2E__GatewayBaseUrl selects the Gateway).";
    }
}
