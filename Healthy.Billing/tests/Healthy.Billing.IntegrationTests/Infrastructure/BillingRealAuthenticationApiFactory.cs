using Healthy.Shared.Testing.Web;

namespace Healthy.Billing.IntegrationTests.Infrastructure;

/// <summary>
/// Fabrique Billing qui ne remplace <b>pas</b> le schéma d'authentification (<c>UseTestAuthentication</c> à <c>false</c>) : l'API garde sa
/// configuration réelle (schéma <c>Development</c> ou garde de démarrage hors Development), pour les tests de mode d'authentification (REV-03-001).
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test.</param>
/// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test.</param>
/// <param name="exchange">Exchange unique du test.</param>
/// <param name="environmentName">Environnement d'hébergement (<c>Development</c> par défaut, <c>Production</c> pour CT-03-005).</param>
public sealed class BillingRealAuthenticationApiFactory(
    string postgresConnectionString,
    string rabbitConnectionString,
    string exchange,
    string environmentName = "Development") : BillingApiFactory(postgresConnectionString, rabbitConnectionString, exchange)
{
    /// <inheritdoc />
    protected override bool UseTestAuthentication => false;

    /// <inheritdoc />
    protected override string HostEnvironmentName => environmentName;
}
