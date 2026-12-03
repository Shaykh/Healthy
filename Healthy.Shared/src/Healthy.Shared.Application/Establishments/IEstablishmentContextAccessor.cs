namespace Healthy.Shared.Application.Establishments;

/// <summary>
/// Positionne le contexte d'établissement d'un traitement (écriture) : middleware HTTP, consommateurs d'événements et tâches planifiées.
/// </summary>
/// <remarks>
/// <para>Usage : <c>using (accessor.Use(establishmentId)) { … }</c>. Les appels s'imbriquent ; à la sortie du bloc, le contexte précédent est restauré.</para>
/// <para>
/// <b>Connexions déjà ouvertes (D3)</b> : les variables de session PostgreSQL sont positionnées à chaque <i>ouverture</i> de connexion. Un changement de
/// contexte par <see cref="Use"/> n'est pas propagé à une connexion déjà ouverte : le <c>DbContext</c> d'un traitement doit être résolu <b>à l'intérieur</b> du
/// bloc <see cref="Use"/> (un <c>DbContext</c> résolu avant, avec une connexion déjà ouverte, garde le contexte précédent côté base).
/// </para>
/// </remarks>
public interface IEstablishmentContextAccessor
{
    /// <summary>Rend actif le contexte donné jusqu'à la libération de l'objet retourné, qui restaure le contexte précédent.</summary>
    /// <param name="establishmentId">Établissement actif, ou <see langword="null"/> pour aucun.</param>
    /// <param name="patientId">Patient actif (portée patient), ou <see langword="null"/>.</param>
    IDisposable Use(Guid? establishmentId, Guid? patientId = null);
}
