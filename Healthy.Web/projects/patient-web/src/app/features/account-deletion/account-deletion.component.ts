import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, DeletionRequest, listMyAppointments, requestAccountDeletion } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { ConfirmService, NoticeComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

import { ActionRunner, ActionState } from '../../core/action-runner';

/**
 * Suppression du compte (US-006 c1, RG-007) : explications, confirmation explicite, puis `requestAccountDeletion` ; l'écran
 * affiche la date d'effet (30 jours). Les sessions étant fermées par le serveur, le patient est invité à quitter ; une
 * reconnexion avant la date annule la demande. Les refus (`patient.deletion_blocked_by_dependent`,
 * `patient.deletion_already_requested`) sont traduits. S'il reste des rendez-vous à venir (les siens et ceux des proches, US-006 c2),
 * l'écran propose de les annuler d'abord, sans rien annuler lui-même ni bloquer la demande.
 */
@Component({
  selector: 'hy-account-deletion',
  imports: [DatePipe, RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, PageHeaderComponent, SectionCardComponent],
  templateUrl: './account-deletion.component.html',
  styleUrl: './account-deletion.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountDeletionComponent implements OnInit {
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
  /** Nombre de rendez-vous à venir ; `null` tant qu'il n'est pas lu. */
  protected readonly upcoming = signal<number | null>(null);
  /** La liste n'a pas pu être lue : on ne dit pas qu'il n'y a aucun rendez-vous. */
  protected readonly upcomingUnknown = signal(false);

  async ngOnInit(): Promise<void> {
    try {
      const { totalCount } = await this.api.invoke(listMyAppointments, { scope: 'upcoming', page: 1, pageSize: 1 });
      this.upcoming.set(totalCount);
    } catch {
      this.upcomingUnknown.set(true);
    }
  }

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
