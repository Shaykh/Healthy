import { inject, Injectable, WritableSignal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { httpErrorDetail } from '@healthy/shared/http';

import { ActionFeedback } from './action-feedback';

/** Signaux d'un écran touchés par une action : occupation et message d'erreur traduit. */
export interface ActionState {
  busy: WritableSignal<boolean>;
  error: WritableSignal<string | null>;
}

/**
 * Exécute une action d'écran (appel d'API) : l'écran est marqué occupé, l'erreur précédente effacée ; en cas d'échec, le message
 * traduit (`httpErrorDetail`, code stable `<domaine>.<raison>`) est placé en haut de l'écran et dans une notification flottante,
 * visible sans défilement (RCT-12-03 à 05, RCT-12-13).
 */
@Injectable({ providedIn: 'root' })
export class ActionRunner {
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);

  /** Retourne `true` si l'action a abouti, `false` si elle a échoué (l'erreur est alors affichée). */
  async run(state: ActionState, action: () => Promise<void>): Promise<boolean> {
    state.busy.set(true);
    state.error.set(null);
    try {
      await action();
      return true;
    } catch (err) {
      this.fail(state, httpErrorDetail(err, this.transloco));
      return false;
    } finally {
      state.busy.set(false);
    }
  }

  /** Signale un refus détecté côté client (message déjà traduit), de la même façon qu'un refus du serveur. */
  fail(state: Pick<ActionState, 'error'>, message: string): void {
    state.error.set(message);
    this.feedback.error(message);
  }
}
