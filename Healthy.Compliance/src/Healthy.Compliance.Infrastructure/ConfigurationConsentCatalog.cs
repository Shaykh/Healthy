using Healthy.Compliance.Application;
using Healthy.Compliance.Application.Ports;
using Microsoft.Extensions.Options;

namespace Healthy.Compliance.Infrastructure;

/// <summary>Catalogue des textes de consentement en vigueur, lu dans <c>Consents:CurrentVersions</c> (D4).</summary>
public sealed class ConfigurationConsentCatalog(IOptions<ConsentOptions> options) : IConsentCatalog
{
    /// <inheritdoc />
    public IReadOnlyList<ConsentRequirementOption> Current => options.Value.CurrentVersions;

    /// <inheritdoc />
    public string? VersionOf(string kind) => options.Value.VersionOf(kind);
}
