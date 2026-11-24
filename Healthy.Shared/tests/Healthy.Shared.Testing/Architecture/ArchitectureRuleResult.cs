using Xunit.Sdk;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Résultat d'une règle d'architecture : succès, ou liste des violations (ou de l'échec de non-vacuité).
/// </summary>
/// <param name="RuleName">Identifiant de la règle (par exemple <c>5.A.1</c>).</param>
/// <param name="Failures">Violations constatées ; vide si la règle est respectée.</param>
public sealed record ArchitectureRuleResult(string RuleName, IReadOnlyList<string> Failures)
{
    /// <summary>Vrai si aucune violation n'a été constatée.</summary>
    public bool IsSuccessful => Failures.Count == 0;

    /// <summary>Lève une exception de test listant les violations, si la règle n'est pas respectée.</summary>
    /// <exception cref="XunitException">La règle n'est pas respectée.</exception>
    public void ThrowIfFailed()
    {
        if (!IsSuccessful)
        {
            var separator = Environment.NewLine + "- ";
            throw new XunitException($"Architecture rule {RuleName} violated:{separator}{string.Join(separator, Failures)}");
        }
    }

    internal static ArchitectureRuleResult Of(string ruleName, IEnumerable<string> failures) =>
        new(ruleName, failures.ToList());
}
