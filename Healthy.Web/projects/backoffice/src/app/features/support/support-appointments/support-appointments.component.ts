import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { SupportAppointment } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  abidjanDateLong,
  abidjanTime,
  appointmentStatusPresentation,
  EmptyStateComponent,
  NoticeComponent,
  SectionCardComponent,
  StatusBadgeComponent,
} from '@healthy/shared/ui';

import { SupportService } from '../support.service';

const PAGE_SIZE = 20;

/**
 * Rendez-vous d'un compte patient pour l'assistance (US-016, D16) : date, praticien, lieu, statut et code ; jamais l'acte, le motif ni
 * le montant. Lus à la demande seulement, chaque consultation étant journalisée par le serveur.
 */
@Component({
  selector: 'app-support-appointments',
  imports: [MatButtonModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, SectionCardComponent, StatusBadgeComponent],
  template: `
    <app-ui-section-card [level]="3" [title]="'supportAppointments.title' | transloco">
      <p class="support-appointments__journal">{{ 'supportAppointments.journal' | transloco }}</p>
      @if (appointments() === null) {
        <button mat-stroked-button type="button" data-testid="show-appointments" [disabled]="busy()" (click)="load(1)">
          {{ 'supportAppointments.show' | transloco }}
        </button>
      }
      @if (error(); as message) {
        <app-ui-notice severity="danger"><span data-testid="error">{{ message }}</span></app-ui-notice>
      }
      @if (appointments(); as list) {
        @if (list.length === 0) {
          <app-ui-empty-state icon="event_busy" [message]="'supportAppointments.empty' | transloco" />
        } @else {
          <div class="support-appointments__wrap">
            <!-- Rôles explicites : empilées en cartes sur petit écran, les lignes perdraient la sémantique du tableau. -->
            <table class="support-appointments__table" role="table">
              <thead role="rowgroup">
                <tr role="row">
                  @for (column of columns; track column) {
                    <th scope="col" role="columnheader">{{ 'supportAppointments.columns.' + column | transloco }}</th>
                  }
                </tr>
              </thead>
              <tbody role="rowgroup">
                @for (appointment of list; track appointment.code) {
                  <tr role="row">
                    <td role="cell" [attr.data-label]="'supportAppointments.columns.date' | transloco">{{ date(appointment.start) }}</td>
                    <td role="cell" [attr.data-label]="'supportAppointments.columns.practitioner' | transloco">{{ appointment.professionalDisplayName }}</td>
                    <td role="cell" [attr.data-label]="'supportAppointments.columns.site' | transloco">{{ appointment.siteName }}</td>
                    <td role="cell" [attr.data-label]="'supportAppointments.columns.status' | transloco">
                      <app-ui-status-badge [label]="'ui.appointmentStatus.' + appointment.status | transloco" [severity]="severity(appointment.status)" />
                    </td>
                    <td role="cell" [attr.data-label]="'supportAppointments.columns.code' | transloco">{{ appointment.code }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (pages() > 1) {
            <div class="support-appointments__pages">
              <button mat-button type="button" data-testid="previous-page" [disabled]="page() === 1 || busy()" (click)="load(page() - 1)">{{ 'supportAppointments.previous' | transloco }}</button>
              <span>{{ 'supportAppointments.position' | transloco: { page: page(), pages: pages() } }}</span>
              <button mat-button type="button" data-testid="next-page" [disabled]="page() >= pages() || busy()" (click)="load(page() + 1)">{{ 'supportAppointments.next' | transloco }}</button>
            </div>
          }
        }
      }
    </app-ui-section-card>
  `,
  styles: `
    .support-appointments__journal {
      margin-block-start: 0;
      color: var(--hy-color-text-secondary);
      font-size: 0.875rem;
    }

    .support-appointments__wrap {
      overflow-x: auto;
    }

    .support-appointments__table {
      inline-size: 100%;
      border-collapse: collapse;
      color: var(--hy-color-text-primary);
    }

    .support-appointments__table th,
    .support-appointments__table td {
      padding: var(--hy-space-8);
      border-block-end: 1px solid var(--hy-color-border-subtle);
      text-align: start;
    }

    .support-appointments__table td:last-child {
      white-space: nowrap;
    }

    /* Petit écran : chaque ligne devient une carte, chaque cellule porte le nom de sa colonne ; aucun défilement horizontal. */
    @media (max-width: 40rem) {
      .support-appointments__table,
      .support-appointments__table tbody,
      .support-appointments__table tr {
        display: block;
      }

      /* Les en-têtes restent lus par les lecteurs d'écran. */
      .support-appointments__table thead {
        position: absolute;
        inline-size: 1px;
        block-size: 1px;
        overflow: hidden;
        clip-path: inset(50%);
        white-space: nowrap;
      }

      .support-appointments__table tr {
        margin-block-end: var(--hy-space-8);
        padding: var(--hy-space-8);
        border: 1px solid var(--hy-color-border-default);
        border-radius: var(--hy-radius-md);
      }

      .support-appointments__table td {
        display: grid;
        grid-template-columns: 7rem minmax(0, 1fr);
        justify-items: start;
        gap: var(--hy-space-8);
        padding: var(--hy-space-4);
        border: 0;
        overflow-wrap: anywhere;
      }

      .support-appointments__table td::before {
        content: attr(data-label) / '';
        color: var(--hy-color-text-secondary);
      }
    }

    .support-appointments__pages {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: var(--hy-space-12);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupportAppointmentsComponent {
  private readonly api = inject(SupportService);
  private readonly transloco = inject(TranslocoService);

  readonly patientId = input.required<string>();
  readonly columns = ['date', 'practitioner', 'site', 'status', 'code'];
  /** `null` tant que rien n'est demandé. */
  readonly appointments = signal<SupportAppointment[] | null>(null);
  readonly page = signal(1);
  readonly total = signal(0);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZE)));

  date(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }

  severity(status: string) {
    return appointmentStatusPresentation(status).severity;
  }

  async load(page: number): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.api.getPatientAppointments(this.patientId(), page);
      this.page.set(page);
      this.total.set(result.totalCount);
      this.appointments.set(result.items);
    } catch (err) {
      // Ni compte ni rendez-vous connu : message neutre, sans distinguer les deux.
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.appointments.set([]);
      } else {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
