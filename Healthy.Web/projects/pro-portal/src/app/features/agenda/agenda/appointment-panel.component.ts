import { AfterViewInit, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Appointment, cancelAppointment, getAppointment } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { AppointmentCardComponent, ConfirmService, NoticeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';

/**
 * Rendez-vous ouvert depuis l'agenda (US-041, D9) : statut, horaire, praticien, lieu, acte, « Patient » et code, jamais le nom ni
 * l'identifiant du patient. Un professionnel autorisé (POL-152) annule un rendez-vous confirmé ou en attente de paiement et à venir, après confirmation ; le
 * motif est libre et facultatif, sans information médicale (V11). Le motif d'un rendez-vous annulé n'est rendu que par le détail
 * (`getAppointment`) : il est lu à l'ouverture, jamais porté par l'agenda.
 */
@Component({
  selector: 'hy-appointment-panel',
  imports: [MatButtonModule, TranslocoPipe, AppointmentCardComponent, NoticeComponent],
  template: `
    <section class="appointment-panel" aria-labelledby="appointment-panel-title">
      <div class="appointment-panel__head">
        <h2 #title id="appointment-panel-title" tabindex="-1">{{ 'agenda.appointment.title' | transloco }}</h2>
        <button mat-button type="button" class="appointment-panel__close" (click)="closed.emit()">{{ 'agenda.appointment.close' | transloco }}</button>
      </div>
      <p class="appointment-panel__patient">{{ 'ui.agendaDay.patient' | transloco }}</p>
      <app-ui-appointment-card [appointment]="appointment()" [practitionerName]="practitionerName()" [siteName]="siteName()" />

      @if (error(); as message) {
        <app-ui-notice severity="danger" class="appointment-panel__error">{{ message }}</app-ui-notice>
      }
      @if (cancellationReason(); as reason) {
        <div class="appointment-panel__cancellation-reason">
          <h3>{{ 'agenda.appointment.cancellationReason' | transloco }}</h3>
          <p>{{ reason }}</p>
        </div>
      }
      @if (cancellable()) {
        <label class="appointment-panel__field">
          <span>{{ 'agenda.appointment.reason' | transloco }}</span>
          <textarea #reason class="appointment-panel__reason" rows="3" maxlength="500" aria-describedby="appointment-panel-hint"></textarea>
        </label>
        <p id="appointment-panel-hint" class="appointment-panel__hint">{{ 'agenda.appointment.reasonHint' | transloco }}</p>
        <button mat-stroked-button type="button" class="appointment-panel__cancel" [disabled]="busy()" (click)="cancel(reason.value)">
          {{ 'agenda.appointment.cancel' | transloco }}
        </button>
      }
    </section>
  `,
  styles: `
    .appointment-panel {
      display: grid;
      gap: var(--hy-space-8);
      max-inline-size: 40rem;
      margin-block-end: var(--hy-space-16);
      padding: var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-subtle);
    }

    .appointment-panel__head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: var(--hy-space-8);
    }

    .appointment-panel h2,
    .appointment-panel h3,
    .appointment-panel p {
      margin: 0;
    }

    .appointment-panel h2 {
      font-size: 1.125rem;
    }

    .appointment-panel h3 {
      font-size: 1rem;
    }

    .appointment-panel__cancellation-reason p {
      white-space: pre-wrap;
      overflow-wrap: anywhere;
    }

    .appointment-panel__field {
      display: grid;
      gap: var(--hy-space-4);
    }

    .appointment-panel__reason {
      inline-size: 100%;
      box-sizing: border-box;
      padding: var(--hy-space-8);
      border: 1px solid var(--hy-color-border-control);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
      font: inherit;
    }

    .appointment-panel__reason:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .appointment-panel__hint {
      color: var(--hy-color-text-secondary);
      font-size: 0.875rem;
    }

    .appointment-panel__cancel {
      justify-self: start;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppointmentPanelComponent implements AfterViewInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly confirm = inject(ConfirmService);
  private readonly feedback = inject(ActionFeedback);

  readonly appointment = input.required<Appointment>();
  readonly practitionerName = input<string>();
  readonly siteName = input<string>();
  /** L'utilisateur a un rôle qui annule (POL-152). */
  readonly canCancel = input(false);
  readonly closed = output<void>();
  /** L'agenda est à relire : annulation faite ou refusée. */
  readonly changed = output<void>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly cancellationReason = signal<string | null>(null);
  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');
  private readonly cancelledId = computed(() => (this.appointment().status === 'cancelled' ? (this.appointment().id as string) : null));

  constructor() {
    effect((onCleanup) => {
      const appointmentId = this.cancelledId();
      let stale = false;
      onCleanup(() => (stale = true));
      this.cancellationReason.set(null);
      if (appointmentId) {
        void this.readCancellationReason(appointmentId, () => stale);
      }
    });
  }

  /** Le panneau apparaît au-dessus de la grille : le focus y est porté (clavier et lecteur d'écran). */
  ngAfterViewInit(): void {
    this.title().nativeElement.focus();
  }

  protected cancellable(): boolean {
    const { status, start } = this.appointment();
    // Un rendez-vous en attente de paiement s'annule aussi (contrat de `cancelAppointment`, D4).
    return this.canCancel() && (status === 'confirmed' || status === 'pending_payment') && Date.parse(start as string) > Date.now();
  }

  private async readCancellationReason(appointmentId: string, stale: () => boolean): Promise<void> {
    try {
      const detail = await this.api.invoke(getAppointment, { appointmentId });
      if (!stale()) {
        this.cancellationReason.set(detail.cancellationReason ?? null);
      }
    } catch (err) {
      if (!stale()) {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    }
  }

  protected cancel(reason: string): void {
    this.confirm.confirm({
      header: this.transloco.translate('agenda.appointment.confirmHeader'),
      message: this.transloco.translate('agenda.appointment.confirmMessage'),
      icon: 'warning',
      danger: true,
      accept: () => void this.doCancel(reason.trim()),
    });
  }

  private async doCancel(reason: string): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.api.invoke(cancelAppointment, { appointmentId: this.appointment().id as string, body: reason ? { reason } : {} });
      this.feedback.success('agenda.appointment.cancelled');
      this.changed.emit();
      this.closed.emit();
    } catch (err) {
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
      this.changed.emit();
    } finally {
      this.busy.set(false);
    }
  }
}
