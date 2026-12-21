using Healthy.Mobile.Core.Api;

namespace Healthy.Mobile.Core.Directory;

/// <summary>Distingue une panne de connexion (le cache « hors connexion » prend le relais) d'une erreur métier.</summary>
public static class ConnectivityProblems
{
    /// <summary>Vrai pour un serveur injoignable ou une passerelle sans réponse (502, 503, 504).</summary>
    public static bool IsConnectivity(this ApiProblem problem) => problem.Status is 502 or 503 or 504;
}
