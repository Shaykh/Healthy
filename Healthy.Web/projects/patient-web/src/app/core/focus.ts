import { afterNextRender, Injector } from '@angular/core';

/**
 * Donne le focus à l'élément `selector` de `host` une fois le prochain rendu terminé : le formulaire ou le bouton visé n'existe
 * dans le DOM qu'après la détection de changements qui suit l'ouverture ou la fermeture d'un formulaire à la demande (RCT-12-14).
 */
export function focusAfterRender(injector: Injector, host: HTMLElement, selector: string): void {
  afterNextRender(() => (host.querySelector(selector) as HTMLElement).focus(), { injector });
}
