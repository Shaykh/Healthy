import { Injectable, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';

import { CONFIRM_MESSAGE_ID, ConfirmDialogComponent } from './confirm-dialog.component';

/** Options d'une confirmation (sous-ensemble de l'ancien `ConfirmationService.confirm` réellement utilisé). */
export interface ConfirmOptions {
  message: string;
  header: string;
  /** Nom d'une icône Material Symbols (par exemple `warning`). */
  icon?: string;
  /** Bouton d'acceptation en couleur d'erreur (suppression). */
  danger?: boolean;
  /** Libellés des boutons ; par défaut ceux de Transloco (`ui.confirm.accept` et `ui.confirm.reject`). */
  acceptLabel?: string;
  rejectLabel?: string;
  accept: () => void;
  reject?: () => void;
}

/** Données transmises au dialogue de confirmation. */
export type ConfirmDialogData = Omit<ConfirmOptions, 'accept' | 'reject'>;

/** Ouvre le dialogue de confirmation et appelle `accept` ou `reject` selon le choix (Échap ou clic extérieur = refus). */
@Injectable({ providedIn: 'root' })
export class ConfirmService {
  private readonly dialog = inject(MatDialog);

  confirm(options: ConfirmOptions): void {
    const { accept, reject, ...data } = options;
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        data,
        role: 'alertdialog',
        // Un `alertdialog` référence son message : le titre est relié automatiquement par MatDialog, pas le message.
        ariaDescribedBy: CONFIRM_MESSAGE_ID,
        width: 'min(28rem, 95vw)',
        autoFocus: 'first-tabbable',
        restoreFocus: true,
      })
      .afterClosed()
      .subscribe((accepted) => {
        if (accepted === true) {
          accept();
        } else {
          reject?.();
        }
      });
  }
}
