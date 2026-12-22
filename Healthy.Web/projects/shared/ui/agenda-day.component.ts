import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { AgendaAvailability, Appointment, Block } from '@healthy/shared/api';

import { abidjanDayKey, abidjanTime, addDays, dayStartIso, DayKey } from './abidjan-time';
import { Severity, StatusBadgeComponent } from './status-badge.component';

/** Icône (Material), sévérité de la charte et mot (`ui.appointmentStatus.<statut>`) de chaque statut de rendez-vous. */
const STATUS_PRESENTATION: Readonly<Record<string, { icon: string; severity: Severity }>> = {
  pending_payment: { icon: 'hourglass_empty', severity: 'warning' },
  pending: { icon: 'schedule', severity: 'warning' },
  confirmed: { icon: 'check_circle', severity: 'success' },
  arrived: { icon: 'how_to_reg', severity: 'info' },
  in_consultation: { icon: 'medical_services', severity: 'info' },
  completed: { icon: 'task_alt', severity: 'neutral' },
  cancelled: { icon: 'cancel', severity: 'danger' },
  no_show: { icon: 'person_off', severity: 'danger' },
  expired: { icon: 'timer_off', severity: 'neutral' },
};

interface Entry {
  kind: 'availability' | 'block' | 'appointment';
  start: string;
  end: string;
  key: string;
  siteId?: string;
  professionalId?: string;
  onlineBooking?: boolean;
  reason?: string;
  status?: string;
  code?: string;
}

/**
 * Une journée de l'agenda (US-041, D9) sous forme de liste chronologique en heure d'Abidjan : plages de disponibilité, blocages
 * (**en pointillés**, avec le mot « Blocage ») et rendez-vous (statut en couleur, icône et mot, la couleur ne porte jamais seule
 * l'information). Réutilisé en vue jour, en colonnes pour la semaine ; l'équivalent mobile est `AgendaDay` (MAUI).
 */
@Component({
  selector: 'app-ui-agenda-day',
  imports: [MatIconModule, TranslocoPipe, StatusBadgeComponent],
  template: `
    @if (entries().length === 0) {
      <p class="agenda-day__empty">{{ 'ui.agendaDay.empty' | transloco }}</p>
    } @else {
      <ul class="agenda-day">
        @for (entry of entries(); track entry.key) {
          <li
            class="agenda-day__entry agenda-day__entry--{{ entry.kind }}"
            [attr.data-style]="entry.kind === 'block' ? 'dashed' : null"
            [attr.data-severity]="entry.kind === 'appointment' ? presentation(entry.status).severity : null"
          >
            <span class="agenda-day__time">{{ time(entry.start) }}–{{ time(entry.end) }}</span>
            @switch (entry.kind) {
              @case ('availability') {
                <span class="agenda-day__title">{{ 'ui.agendaDay.availability' | transloco }}</span>
                <app-ui-status-badge
                  [label]="(entry.onlineBooking ? 'ui.agendaDay.online' : 'ui.agendaDay.offline') | transloco"
                  [severity]="entry.onlineBooking ? 'success' : 'neutral'"
                />
              }
              @case ('block') {
                <span class="agenda-day__title">{{ 'ui.agendaDay.block' | transloco }}</span>
                @if (entry.reason) {
                  <span class="agenda-day__reason">{{ entry.reason }}</span>
                }
              }
              @case ('appointment') {
                <mat-icon class="agenda-day__icon" aria-hidden="true">{{ presentation(entry.status).icon }}</mat-icon>
                <span class="agenda-day__title">{{ 'ui.appointmentStatus.' + (entry.status ?? 'pending') | transloco }}</span>
                @if (entry.code) {
                  <span class="agenda-day__code">{{ entry.code }}</span>
                }
              }
            }
            @if (showPractitioner() && entry.professionalId) {
              <span class="agenda-day__practitioner">{{ practitionerNames()[entry.professionalId] ?? '' }}</span>
            }
            @if (entry.siteId && siteNames()[entry.siteId]) {
              <span class="agenda-day__site">{{ siteNames()[entry.siteId] }}</span>
            }
          </li>
        }
      </ul>
    }
  `,
  styles: `
    .agenda-day {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .agenda-day__entry {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8);
      padding: var(--hy-space-8) var(--hy-space-12);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
    }

    .agenda-day__entry--availability {
      border-inline-start: 4px solid var(--hy-color-primary-default);
    }

    /* Blocage : trait en pointillés, jamais la couleur seule. */
    .agenda-day__entry--block {
      border: 2px dashed var(--hy-color-border-control);
      background: var(--hy-color-surface-sunken);
    }

    .agenda-day__entry--appointment[data-severity='success'] {
      border-inline-start: 4px solid var(--hy-color-success-solid);
      background: var(--hy-color-success-container);
    }

    .agenda-day__entry--appointment[data-severity='info'] {
      border-inline-start: 4px solid var(--hy-color-info-solid);
      background: var(--hy-color-info-container);
    }

    .agenda-day__entry--appointment[data-severity='warning'] {
      border-inline-start: 4px solid var(--hy-color-warning-solid);
      background: var(--hy-color-warning-container);
    }

    .agenda-day__entry--appointment[data-severity='danger'] {
      border-inline-start: 4px solid var(--hy-color-danger-solid);
      background: var(--hy-color-danger-container);
    }

    .agenda-day__entry--appointment[data-severity='neutral'] {
      border-inline-start: 4px solid var(--hy-color-border-control);
    }

    .agenda-day__time {
      font-variant-numeric: tabular-nums;
      font-weight: var(--hy-font-weight-bold);
    }

    .agenda-day__reason,
    .agenda-day__site,
    .agenda-day__practitioner,
    .agenda-day__code {
      color: var(--hy-color-text-secondary);
      font-size: 0.875rem;
    }

    .agenda-day__icon {
      inline-size: 1.25rem;
      block-size: 1.25rem;
      font-size: 1.25rem;
    }

    .agenda-day__empty {
      margin: 0;
      color: var(--hy-color-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgendaDayComponent {
  private readonly transloco = inject(TranslocoService);
  private readonly lang = signal(this.transloco.getActiveLang());

  /** Jour affiché (`AAAA-MM-JJ`, jour d'Abidjan). */
  readonly day = input.required<DayKey>();
  readonly availability = input<AgendaAvailability[]>([]);
  readonly blocks = input<Block[]>([]);
  readonly appointments = input<Appointment[]>([]);
  /** Noms des sites par identifiant ; sans nom, le site n'est pas affiché (jamais d'identifiant brut). */
  readonly siteNames = input<Record<string, string>>({});
  readonly practitionerNames = input<Record<string, string>>({});
  /** Affiche le praticien de chaque entrée (secrétariat, plusieurs praticiens). */
  readonly showPractitioner = input(false);

  protected readonly entries = computed<Entry[]>(() => {
    const day = this.day();
    const startMs = new Date(dayStartIso(day)).getTime();
    const endMs = new Date(dayStartIso(addDays(day, 1))).getTime();
    const overlaps = (start: string, end: string): boolean => new Date(start).getTime() < endMs && new Date(end).getTime() > startMs;
    const list: Entry[] = [
      ...this.availability()
        .filter((a) => abidjanDayKey(a.start) === day)
        .map<Entry>((a) => ({ kind: 'availability', start: a.start, end: a.end, key: `a-${a.ruleId}-${a.start}`, siteId: a.siteId, professionalId: a.professionalId, onlineBooking: a.onlineBooking })),
      ...this.blocks()
        .filter((b) => overlaps(b.from, b.to))
        .map<Entry>((b) => ({ kind: 'block', start: b.from, end: b.to, key: `b-${b.id}`, professionalId: b.professionalId, reason: b.reason })),
      ...this.appointments()
        .filter((a) => !!a.start && !!a.end && abidjanDayKey(a.start) === day)
        .map<Entry>((a) => ({ kind: 'appointment', start: a.start as string, end: a.end as string, key: `r-${a.id}`, siteId: a.siteId, professionalId: a.professionalId, status: a.status, code: a.code })),
    ];
    return list.sort((x, y) => x.start.localeCompare(y.start) || x.kind.localeCompare(y.kind));
  });

  constructor() {
    this.transloco.langChanges$.subscribe((lang) => this.lang.set(lang));
  }

  protected time(iso: string): string {
    return abidjanTime(iso, this.lang());
  }

  protected presentation(status: string | undefined): { icon: string; severity: Severity } {
    return STATUS_PRESENTATION[status ?? ''] ?? { icon: 'event', severity: 'neutral' };
  }
}
