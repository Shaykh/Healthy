import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, DeletionRequest, requestAccountDeletion } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { ConfirmService, NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

import { ActionRunner, ActionState } from '../../core/action-runner';

/**
 * Suppression du compte (US-006 c1, RG-007) : explications, confirmation explicite, puis `requestAccountDeletion` ; l'écran
 * affiche la date d'effet (30 jours). Les sessions étant fermées par le serveur, le patient est invité à quitter ; une
 * reconnexion avant la date annule la demande. Les refus (`patient.deletion_blocked_by_dependent`,
 * `patient.deletion_already_requested`) sont traduits.
 */
@Component({
  selector: 'hy-account-deletion',
  imports: [DatePipe, MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent, SectionCardComponent],
  templateUrl: './account-deletion.component.html',
  styleUrl: './account-deletion.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountDeletionComponent {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly runner = inject(ActionRunner);
  private readonly confirm = inject(ConfirmService);
  private readonly auth = inject(AuthService);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly state: ActionState = { busy: this.busy, error: this.error };
  /** Demande enregistrée (date d'effet), `null` avant la confirmation. */
  protected readonly requested = signal<DeletionRequest | null>(null);

  /** Demande la confirmation explicite avant d'envoyer la demande de suppression. */
  protected ask(): void {
    this.confirm.confirm({
      header: this.transloco.translate('deletion.confirmTitle'),
      message: this.transloco.translate('deletion.confirmMessage'),
      icon: 'warning',
      danger: true,
      acceptLabel: this.transloco.translate('deletion.confirmAccept'),
      accept: () => {
        void this.request();
      },
    });
  }

  protected logout(): void {
    this.auth.logout();
  }

  private async request(): Promise<void> {
    await this.runner.run(this.state, async () => {
      this.requested.set(await this.api.invoke(requestAccountDeletion));
    });
  }
}
