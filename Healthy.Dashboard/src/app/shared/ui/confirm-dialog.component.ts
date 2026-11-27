import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { TranslocoPipe } from '@jsverse/transloco';

import type { ConfirmDialogData } from './confirm.service';

/**
 * Dialogue de confirmation (rôle `alertdialog`) : le focus initial est sur le premier bouton, « Non » (choix sûr) ;
 * Échap ou un clic extérieur ferme le dialogue sans accepter.
 */
@Component({
  selector: 'app-ui-confirm-dialog',
  imports: [MatButtonModule, MatDialogModule, MatIconModule, TranslocoPipe],
  template: `
    <h2 mat-dialog-title class="hd-confirm__title">
      @if (data.icon) {
        <mat-icon class="hd-confirm__icon" aria-hidden="true">{{ data.icon }}</mat-icon>
      }
      {{ data.header }}
    </h2>
    <mat-dialog-content class="hd-confirm__message">{{ data.message }}</mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" class="hd-confirm__reject" (click)="close(false)">
        {{ data.rejectLabel ?? ('ui.confirm.reject' | transloco) }}
      </button>
      <button
        mat-flat-button
        type="button"
        class="hd-confirm__accept"
        [class.hd-confirm__accept--danger]="data.danger"
        (click)="close(true)"
      >
        {{ data.acceptLabel ?? ('ui.confirm.accept' | transloco) }}
      </button>
    </mat-dialog-actions>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .hd-confirm__title {
      display: flex;
      align-items: center;
      gap: 0.5rem;
    }

    .hd-confirm__accept--danger {
      --mat-button-filled-container-color: var(--hd-danger);
      --mat-button-filled-label-text-color: #fff;
    }
  `,
})
export class ConfirmDialogComponent {
  readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
  private readonly reference = inject<MatDialogRef<ConfirmDialogComponent, boolean>>(MatDialogRef);

  close(accepted: boolean): void {
    this.reference.close(accepted);
  }
}
