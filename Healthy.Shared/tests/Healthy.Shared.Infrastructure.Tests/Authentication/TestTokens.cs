using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>
/// Émetteur de jetons de test : une clé RSA locale par émetteur, aucune requête réseau (les métadonnées OIDC sont remplacées par une configuration statique).
/// </summary>
internal sealed class TestIssuer : IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);

    public TestIssuer(string authority, string? publicIssuer = null)
    {
        Authority = authority;
        Issuer = publicIssuer ?? authority;
        Key = new RsaSecurityKey(_rsa) { KeyId = Guid.NewGuid().ToString("N") };
    }

    public string Authority { get; }

    /// <summary>Émetteur annoncé par les jetons (<c>iss</c>) : celui des métadonnées, différent de l'<c>Authority</c> quand l'hôte public diffère de l'hôte interne (D24).</summary>
    public string Issuer { get; }

    public RsaSecurityKey Key { get; }

    /// <summary>Remplace les métadonnées OIDC du schéma <paramref name="scheme"/> par la clé locale (aucun appel réseau).</summary>
    public void TrustIn(IServiceCollection services, string scheme)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(Key);
        services.Configure<JwtBearerOptions>(
            scheme,
            options => options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration));
    }

    /// <summary>Signe un jeton d'accès avec la clé de cet émetteur.</summary>
    public string CreateToken(string audience, IDictionary<string, object>? claims = null, string? issuerOverride = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuerOverride ?? Issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.RsaSha256),
            Claims = claims ?? new Dictionary<string, object> { ["sub"] = "test-user" }
        });

    public void Dispose() => _rsa.Dispose();
}
