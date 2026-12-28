import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

import { NotificationSnackComponent } from './notification-snack.component';

/** Gravité d'une notification (seules `success` et `error` sont utilisées aujourd'hui, comme avec l'ancien `MessageService`). */
export type NotificationSeverity = 'success' | 'info' | 'warn' | 'error';

/** Message à afficher (même forme que l'ancien `MessageService.add`). */
export interface NotificationMessage {
  severity: NotificationSeverity;
  summary: string;
  detail?: string;
  /** Durée d'affichage en millisecondes (3000 par défaut). */
  life?: number;
}

/** Résultat d'action que chaque gravité rend caduc. */
const OPPOSITE: Partial<Record<NotificationSeverity, NotificationSeverity>> = { success: 'error', error: 'success' };

/** Durée d'affichage par défaut d'une notification, en millisecondes. */
export const DEFAULT_NOTIFICATION_LIFE_MS = 3000;

/**
 * Notifications du Dashboard, au-dessus de `MatSnackBar`.
 * `MatSnackBar` n'affiche qu'un message à la fois : les messages sont mis en file d'attente et affichés l'un après l'autre
 * (décision D21, changement de comportement par rapport aux messages empilés de l'ancien toast PrimeNG).
 * Exception : un succès remplace une erreur encore affichée ou en attente, et inversement, pour que le résultat de la dernière action se voie tout de suite.
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly snackBar = inject(MatSnackBar);
  private readonly queue: NotificationMessage[] = [];
  private current: { severity: NotificationSeverity; dismiss: () => void } | null = null;

  /** Ajoute un message à la file ; il est affiché dès que les précédents sont fermés, ou tout de suite s'il contredit celui affiché. */
  add(message: NotificationMessage): void {
    const obsolete = OPPOSITE[message.severity];
    for (let i = this.queue.length - 1; i >= 0; i--) {
      if (this.queue[i].severity === obsolete) {
        this.queue.splice(i, 1);
      }
    }
    this.queue.push(message);
    if (this.current && this.current.severity === obsolete) {
      this.current.dismiss();
    }
    this.showNext();
  }

  private showNext(): void {
    if (this.current) {
      return;
    }
    const message = this.queue.shift();
    if (!message) {
      return;
    }
    const reference = this.snackBar.openFromComponent(NotificationSnackComponent, {
      data: message,
      duration: message.life ?? DEFAULT_NOTIFICATION_LIFE_MS,
      horizontalPosition: 'right',
      verticalPosition: 'top',
      panelClass: ['hd-snack', `hd-snack--${message.severity}`],
      // Les erreurs sont annoncées immédiatement par les lecteurs d'écran, les autres messages sans interrompre.
      politeness: message.severity === 'error' ? 'assertive' : 'polite',
    });
    this.current = { severity: message.severity, dismiss: () => reference.dismiss() };
    reference.afterDismissed().subscribe(() => {
      this.current = null;
      this.showNext();
    });
  }
}
