import { inject, Injectable } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { NotificationService } from '@healthy/shared/ui';

/** Durée d'affichage d'une notification d'erreur, plus longue que celle d'un succès : le message est souvent plus long à lire. */
export const ERROR_FEEDBACK_LIFE_MS = 8000;

/**
 * Retour d'une action des écrans du portail patient (enregistrement, dépôt, soumission, invitation…) par une notification flottante
 * (`NotificationService`, en haut à droite), visible quel que soit le défilement de la page : les messages placés en haut de
 * l'écran restent, mais ne se voient pas quand l'action est lancée en bas d'une page longue (recette de l'itération 12).
 */
@Injectable({ providedIn: 'root' })
export class ActionFeedback {
  private readonly notifications = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  /** Confirme le succès d'une action par le message traduit de la clé `key`. */
  success(key: string, params?: Record<string, unknown>): void {
    this.notifications.add({ severity: 'success', summary: this.transloco.translate(key, params) });
  }

  /** Signale l'échec d'une action par un message déjà traduit (`httpErrorDetail` ou contrôle local). */
  error(message: string): void {
    this.notifications.add({ severity: 'error', summary: message, life: ERROR_FEEDBACK_LIFE_MS });
  }
}
