using Healthy.Compliance.Infrastructure.Persistence;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Compliance.IntegrationTests.Infrastructure;

/// <summary>
/// Hôte de test du service Compliance : API réelle sur la base PostgreSQL des fixtures, magasin de documents <b>simulé</b> (sauf si
/// <paramref name="documentStoreSettings"/> le remplace), authentification par en-têtes (<see cref="ClaimsTestAuthenticationHandler"/>).
/// Sans courtier (<paramref name="rabbitConnectionString"/> vide), l'outbox et les consommateurs sont retirés de l'hôte.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test (superutilisateur : les migrations créent le schéma).</param>
/// <param name="rabbitConnectionString">Chaîne <c>amqp://</c> du courtier, ou vide.</param>
/// <param name="exchange">Exchange unique du test, ou vide sans courtier.</param>
/// <param name="documentStoreSettings">Réglages <c>DocumentStore:*</c> à imposer (clé sans préfixe) ; par défaut <c>Provider=Simulator</c>.</param>
public sealed class ComplianceApiFactory(
    string postgresConnectionString,
    string rabbitConnectionString = "",
    string exchange = "",
    IReadOnlyDictionary<string, string>? documentStoreSettings = null)
    : ApiFactoryBase<Program, ComplianceDbContext>(postgresConnectionString, rabbitConnectionString, exchange)
{
    /// <inheritdoc />
    protected override bool UseTestAuthentication => false;

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        var settings = documentStoreSettings ?? new Dictionary<string, string> { ["Provider"] = "Simulator" };
        foreach (var (key, value) in settings)
            builder.UseSetting($"DocumentStore:{key}", value);

        builder.ConfigureTestServices(services => services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = ClaimsTestAuthenticationHandler.SchemeName;
                options.DefaultAuthenticateScheme = ClaimsTestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = ClaimsTestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = ClaimsTestAuthenticationHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, ClaimsTestAuthenticationHandler>(ClaimsTestAuthenticationHandler.SchemeName, _ => { }));
    }
}
