import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import {
  MAT_SNACK_BAR_DATA,
  MatSnackBarAction,
  MatSnackBarActions,
  MatSnackBarLabel,
  MatSnackBarRef,
} from '@angular/material/snack-bar';
import { TranslocoPipe } from '@jsverse/transloco';

import type { NotificationMessage } from './notification.service';

/** Contenu d'une notification : résumé en gras, détail, bouton de fermeture (étiquette accessible traduite). */
@Component({
  selector: 'app-ui-notification-snack',
  imports: [MatIconModule, MatSnackBarLabel, MatSnackBarActions, MatSnackBarAction, TranslocoPipe],
  template: `
    <span matSnackBarLabel class="hd-snack__text">
      <strong class="hd-snack__summary">{{ data.summary }}</strong>
      @if (data.detail) {
        <span class="hd-snack__detail">{{ data.detail }}</span>
      }
    </span>
    <span matSnackBarActions>
      <button
        matSnackBarAction
        type="button"
        class="hd-snack__close"
        [attr.aria-label]="'ui.notifications.close' | transloco"
        (click)="reference.dismissWithAction()"
      >
        <mat-icon aria-hidden="true">close</mat-icon>
      </button>
    </span>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .hd-snack__text {
      display: flex;
      flex-direction: column;
      gap: 0.15rem;
    }

    .hd-snack__detail {
      font-size: 0.8125rem;
      opacity: 0.9;
    }
  `,
})
export class NotificationSnackComponent {
  readonly data = inject<NotificationMessage>(MAT_SNACK_BAR_DATA);
  readonly reference = inject<MatSnackBarRef<NotificationSnackComponent>>(MatSnackBarRef);
}
