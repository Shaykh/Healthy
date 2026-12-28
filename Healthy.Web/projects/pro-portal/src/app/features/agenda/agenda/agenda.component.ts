import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Agenda, Api, Appointment, getAgenda } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  abidjanDayKey,
  abidjanDayLabel,
  addDays,
  AgendaDayComponent,
  appointmentStatusPresentation,
  AppointmentStatusPresentation,
  dayStartIso,
  DayKey,
  FORM_FIELD_DEFAULTS,
  NoticeComponent,
  PageHeaderComponent,
} from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { AgendaReferences } from '../agenda-references';
import { AgendaScope } from '../agenda-scope';
import { AgendaView, agendaWindow, shiftAnchor } from '../agenda-window';
import { AppointmentPanelComponent } from './appointment-panel.component';

const VIEWS: readonly AgendaView[] = ['day', 'week', 'month'];

/** Décompte des rendez-vous d'un jour pour un statut (vue mois). */
type StatusCount = AppointmentStatusPresentation & { status: string; count: number };

/** Décomptes par statut, dans l'ordre de première apparition. */
function countByStatus(appointments: Appointment[]): StatusCount[] {
  const counts = new Map<string, number>();
  for (const { status = 'pending' } of appointments) {
    counts.set(status, (counts.get(status) ?? 0) + 1);
  }
  return [...counts].map(([status, count]) => ({ status, count, ...appointmentStatusPresentation(status) }));
}

/**
 * Agenda du portail pro (US-041, RG-047, D9) : vues jour, semaine et mois (fenêtre de 42 jours au plus), filtres praticien et
 * site. Le praticien ne voit que le sien ; le secrétariat, l'accueil et l'administrateur choisissent le praticien ; l'accueil lit
 * sans gérer (aucun lien de gestion). Plages, blocages (pointillés) et rendez-vous (statut en couleur, icône et mot) sont
 * rendus par `app-ui-agenda-day`, en heure d'Abidjan.
 */
@Component({
  selector: 'hy-agenda',
  imports: [RouterLink, MatButtonModule, MatIconModule, AppointmentPanelComponent, MatFormFieldModule, MatInputModule, TranslocoPipe, AgendaDayComponent, NoticeComponent, PageHeaderComponent],
  providers: [FORM_FIELD_DEFAULTS],
  template: `
    <section class="agenda">
      <app-ui-page-header [title]="'agenda.title' | transloco" [intro]="'agenda.intro' | transloco" />

      <div class="agenda__toolbar">
        <div class="agenda__views agenda__segmented" role="group" [attr.aria-label]="'agenda.views.label' | transloco">
          @for (v of views; track v) {
            <button type="button" mat-stroked-button class="agenda__view-{{ v }}" [attr.aria-pressed]="view() === v" (click)="setView(v)">
              {{ 'agenda.views.' + v | transloco }}
            </button>
          }
        </div>
        <!-- Navigation dans le temps : boutons texte avec chevrons, distincts de la bascule de vue (ANO-15-015). -->
        <div class="agenda__nav" role="group" [attr.aria-label]="'agenda.nav.label' | transloco">
          <button type="button" mat-button class="agenda__previous" (click)="shift(-1)"><span aria-hidden="true">‹ </span>{{ 'agenda.nav.previous' | transloco }}</button>
          <button type="button" mat-button class="agenda__today" (click)="today()">{{ 'agenda.nav.today' | transloco }}</button>
          <button type="button" mat-button class="agenda__next" (click)="shift(1)">{{ 'agenda.nav.next' | transloco }}<span aria-hidden="true"> ›</span></button>
        </div>
        <h2 class="agenda__range" aria-live="polite">{{ rangeLabel() }}</h2>
        @if (scope.canManage()) {
          <a mat-flat-button class="agenda__manage" routerLink="/agenda/availability">{{ 'agenda.manage' | transloco }}</a>
        }
      </div>

      <div class="agenda__filters">
        @if (!scope.ownOnly()) {
          <mat-form-field floatLabel="always">
            <mat-label>{{ 'agenda.practitioner' | transloco }}</mat-label>
            <select matNativeControl class="agenda__practitioner" [value]="practitionerId()" (change)="practitionerId.set($any($event.target).value)">
              <option value="">{{ 'agenda.allPractitioners' | transloco }}</option>
              @for (p of references.practitioners(); track p.id) {
                <option [value]="p.id">{{ p.name }}</option>
              }
            </select>
          </mat-form-field>
        }
        @if (references.sites().length > 0) {
          <mat-form-field floatLabel="always">
            <mat-label>{{ 'agenda.site' | transloco }}</mat-label>
            <select matNativeControl class="agenda__site" [value]="siteId()" (change)="siteId.set($any($event.target).value)">
              <option value="">{{ 'agenda.allSites' | transloco }}</option>
              @for (s of references.sites(); track s.id) {
                <option [value]="s.id">{{ s.name }}</option>
              }
            </select>
          </mat-form-field>
        }
      </div>

      @if (error(); as message) {
        <app-ui-notice severity="danger" class="agenda__error">{{ message }}</app-ui-notice>
      }
      @if (loading()) {
        <p class="agenda__loading" role="status">{{ 'agenda.loading' | transloco }}</p>
      }

      @for (appointment of selected(); track appointment.id) {
        <hy-appointment-panel [appointment]="appointment" [practitionerName]="references.practitionerNames()[appointment.professionalId ?? '']"
          [siteName]="references.siteNames()[appointment.siteId ?? '']" [canCancel]="scope.canCancel()" (closed)="selectedId.set('')" (changed)="reload()" />
      }
      @if (missing()) {
        <app-ui-notice severity="info" class="agenda__missing">{{ 'agenda.appointment.notFound' | transloco }}</app-ui-notice>
      }

      @if (agenda(); as data) {
        @switch (view()) {
          @case ('day') {
            <div class="agenda__day-view">
              <app-ui-agenda-day [day]="anchor()" [availability]="data.availability" [blocks]="data.blocks" [appointments]="data.appointments"
                [siteNames]="references.siteNames()" [practitionerNames]="references.practitionerNames()" [showPractitioner]="showPractitioner()"
                [selectable]="true" (appointmentSelected)="open($event)" />
            </div>
          }
          @case ('week') {
            <div class="agenda__week">
              @for (day of days(); track day) {
                <section class="agenda__column" [class.agenda__column--today]="day === todayKey">
                  <h3 class="agenda__column-title">{{ dayLabel(day) }}</h3>
                  <app-ui-agenda-day [day]="day" [availability]="data.availability" [blocks]="data.blocks" [appointments]="data.appointments"
                    [siteNames]="references.siteNames()" [practitionerNames]="references.practitionerNames()" [showPractitioner]="showPractitioner()"
                [selectable]="true" (appointmentSelected)="open($event)" />
                </section>
              }
            </div>
          }
          @case ('month') {
            <div class="agenda__month" role="grid">
              @for (cell of monthCells(data); track cell.day) {
                <button type="button" class="agenda__cell" role="gridcell"
                  [class.agenda__cell--today]="cell.day === todayKey" [class.agenda__cell--outside]="!cell.inMonth" (click)="openDay(cell.day)">
                  <span class="agenda__cell-day">{{ cell.number }}</span>
                  @if (cell.availability > 0) {
                    <span class="agenda__cell-count">{{ 'agenda.month.availability' | transloco: { count: cell.availability } }}</span>
                  }
                  @if (cell.blocks > 0) {
                    <span class="agenda__cell-count agenda__cell-count--block">{{ 'agenda.month.blocks' | transloco: { count: cell.blocks } }}</span>
                  }
                  @if (cell.appointments > 0) {
                    <span class="agenda__cell-count">{{ 'agenda.month.appointments' | transloco: { count: cell.appointments } }}</span>
                  }
                  @for (item of cell.statuses; track item.status) {
                    <span class="agenda__cell-status" [attr.data-severity]="item.severity">
                      <mat-icon aria-hidden="true">{{ item.icon }}</mat-icon>
                      {{ item.count }} {{ 'ui.appointmentStatus.' + item.status | transloco }}
                    </span>
                  }
                </button>
              }
            </div>
          }
        }
      }
    </section>
  `,
  styles: `
    .agenda {
      display: block;
      max-inline-size: 90rem;
      margin: 0 auto;
    }

    .agenda__toolbar,
    .agenda__filters,
    .agenda__views,
    .agenda__nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8);
    }

    .agenda__toolbar {
      margin-block-end: var(--hy-space-12);
      gap: var(--hy-space-16);
    }

    .agenda__filters {
      margin-block-end: var(--hy-space-16);
    }

    .agenda__range {
      margin: 0;
      font-size: 1.125rem;
      color: var(--hy-color-text-primary);
    }

    .agenda__manage {
      margin-inline-start: auto;
    }

    /* Bascule de vue (ANO-15-015) : boutons accolés, le choix actif plein, pour la distinguer de la navigation dans le temps. */
    .agenda__segmented {
      gap: 0;
      flex-wrap: nowrap;
    }

    .agenda__segmented button {
      border-radius: 0;
      margin: 0;
    }

    .agenda__segmented button + button {
      margin-inline-start: -1px;
    }

    .agenda__segmented button:first-child {
      border-start-start-radius: var(--hy-radius-md);
      border-end-start-radius: var(--hy-radius-md);
    }

    .agenda__segmented button:last-child {
      border-start-end-radius: var(--hy-radius-md);
      border-end-end-radius: var(--hy-radius-md);
    }

    .agenda__segmented button[aria-pressed='true'] {
      background: var(--hy-color-primary-default);
      color: var(--hy-color-text-on-primary);
      font-weight: var(--hy-font-weight-bold);
    }

    .agenda__nav {
      gap: var(--hy-space-4);
    }

    /* Tablette : colonnes de la semaine qui passent à la ligne plutôt que de déborder. */
    .agenda__week {
      display: grid;
      gap: var(--hy-space-12);
      grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr));
    }

    .agenda__column {
      padding: var(--hy-space-8);
      border: 1px solid var(--hy-color-border-subtle);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-subtle);
    }

    .agenda__column--today {
      border-color: var(--hy-color-primary-default);
    }

    .agenda__column-title {
      margin: 0 0 var(--hy-space-8);
      font-size: 0.9375rem;
      text-transform: capitalize;
    }

    .agenda__month {
      display: grid;
      gap: var(--hy-space-4);
      grid-template-columns: repeat(7, minmax(0, 1fr));
    }

    .agenda__cell {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: var(--hy-space-4);
      min-block-size: 5.5rem;
      padding: var(--hy-space-8);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
      font: inherit;
      text-align: start;
      cursor: pointer;
    }

    .agenda__cell--outside {
      background: var(--hy-color-surface-sunken);
      color: var(--hy-color-text-muted);
    }

    .agenda__cell--today {
      border: 2px solid var(--hy-color-primary-default);
    }

    .agenda__cell-day {
      font-weight: var(--hy-font-weight-bold);
    }

    .agenda__cell-count {
      font-size: 0.75rem;
      color: var(--hy-color-text-secondary);
    }

    .agenda__cell-status {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-4);
      font-size: 0.75rem;
      color: var(--hy-color-text-secondary);
      overflow-wrap: anywhere;
    }

    .agenda__cell-status mat-icon {
      inline-size: 1rem;
      block-size: 1rem;
      font-size: 1rem;
    }

    .agenda__cell-status[data-severity='success'] {
      color: var(--hy-color-success-text);
    }

    .agenda__cell-status[data-severity='info'] {
      color: var(--hy-color-info-text);
    }

    .agenda__cell-status[data-severity='warning'] {
      color: var(--hy-color-warning-text);
    }

    .agenda__cell-status[data-severity='danger'] {
      color: var(--hy-color-danger-text);
    }

    .agenda__cell-count--block {
      text-decoration: underline dashed;
    }

    .agenda__cell:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .agenda__loading {
      color: var(--hy-color-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgendaComponent {
  protected readonly scope = inject(AgendaScope);
  protected readonly references = inject(AgendaReferences);
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);

  protected readonly views = VIEWS;
  protected readonly todayKey: DayKey = abidjanDayKey(new Date().toISOString());
  protected readonly view = signal<AgendaView>('week');
  protected readonly anchor = signal<DayKey>(this.todayKey);
  protected readonly practitionerId = signal('');
  protected readonly siteId = signal('');
  protected readonly agenda = signal<Agenda | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly selectedId = signal('');
  private readonly version = signal(0);
  /** Rendez-vous ouvert (liste d'un élément au plus) : relu dans l'agenda chargé, il disparaît avec lui. */
  protected readonly selected = computed(() => this.agenda()?.appointments.filter((a) => a.id === this.selectedId()) ?? []);
  /** Lien vers un rendez-vous qui n'est plus dans l'agenda chargé. */
  protected readonly missing = computed(() => !!this.selectedId() && !!this.agenda() && !this.loading() && this.selected().length === 0);

  private readonly window = computed(() => agendaWindow(this.view(), this.anchor()));
  protected readonly days = computed(() => Array.from({ length: this.window().days }, (_, i) => addDays(this.window().from, i)));
  protected readonly showPractitioner = computed(() => !this.scope.ownOnly() && this.practitionerId() === '');

  protected readonly rangeLabel = computed(() => {
    const lang = this.transloco.getActiveLang();
    const { from, days } = this.window();
    if (this.view() === 'day') {
      return abidjanDayLabel(from, lang);
    }
    if (this.view() === 'month') {
      return new Intl.DateTimeFormat(lang, { timeZone: 'UTC', month: 'long', year: 'numeric' }).format(new Date(`${this.anchor()}T00:00:00Z`));
    }
    return `${abidjanDayLabel(from, lang)} – ${abidjanDayLabel(addDays(from, days - 1), lang)}`;
  });

  /** Cellules de la grille du mois (42 jours) avec leurs décomptes ; appelée seulement quand l'agenda est chargé. */
  protected monthCells(data: Agenda): { day: DayKey; number: number; inMonth: boolean; availability: number; blocks: number; appointments: number; statuses: StatusCount[] }[] {
    const month = this.anchor().slice(0, 7);
    return this.days().map((day) => {
      const dayStart = Date.parse(dayStartIso(day));
      const dayEnd = Date.parse(dayStartIso(addDays(day, 1)));
      const appointments = data.appointments.filter((a) => !!a.start && abidjanDayKey(a.start) === day);
      return {
        day,
        number: Number(day.slice(8)),
        inMonth: day.startsWith(month),
        availability: data.availability.filter((a) => abidjanDayKey(a.start) === day).length,
        blocks: data.blocks.filter((b) => Date.parse(b.from) < dayEnd && Date.parse(b.to) > dayStart).length,
        appointments: appointments.length,
        statuses: countByStatus(appointments),
      };
    });
  }

  constructor() {
    // Lien venu d'ailleurs (refus d'un blocage, RG-045) : jour du rendez-vous et rendez-vous à ouvrir.
    const query = inject(ActivatedRoute).snapshot.queryParamMap;
    const date = query.get('date') ?? '';
    if (/^\d{4}-\d{2}-\d{2}$/.test(date)) {
      this.anchor.set(date);
      this.view.set('day');
      this.selectedId.set(query.get('appointment') ?? '');
    }
    effect(() => {
      const establishmentId = this.active.establishmentId();
      void this.references.load(establishmentId);
    });
    effect(() => {
      const request = {
        establishmentId: this.active.establishmentId(),
        view: this.view(),
        window: this.window(),
        practitionerId: this.practitionerId(),
        siteId: this.siteId(),
        ownId: this.scope.ownOnly() ? this.scope.ownProfessionalId() : null,
        version: this.version(),
      };
      untracked(() => void this.load(request));
    });
  }

  protected setView(view: AgendaView): void {
    this.view.set(view);
  }

  protected shift(step: 1 | -1): void {
    this.anchor.set(shiftAnchor(this.view(), this.anchor(), step));
  }

  protected today(): void {
    this.anchor.set(this.todayKey);
  }

  protected open(appointment: Appointment): void {
    this.selectedId.set(appointment.id as string);
  }

  protected reload(): void {
    this.version.update((v) => v + 1);
  }

  protected openDay(day: DayKey): void {
    this.anchor.set(day);
    this.view.set('day');
  }

  protected dayLabel(day: DayKey): string {
    return abidjanDayLabel(day, this.transloco.getActiveLang());
  }

  private async load(request: {
    establishmentId: string | null;
    view: AgendaView;
    window: { from: DayKey; days: number };
    practitionerId: string;
    siteId: string;
    ownId: string | null;
    version: number;
  }): Promise<void> {
    if (!request.establishmentId) {
      this.agenda.set(null);
      return;
    }
    const professionalIds = request.ownId ? [request.ownId] : request.practitionerId ? [request.practitionerId] : undefined;
    this.loading.set(true);
    this.error.set(null);
    try {
      this.agenda.set(
        await this.api.invoke(getAgenda, {
          'X-Establishment-Id': request.establishmentId,
          from: dayStartIso(request.window.from),
          to: dayStartIso(addDays(request.window.from, request.window.days)),
          view: request.view,
          ...(professionalIds ? { professionalIds } : {}),
          ...(request.siteId ? { siteId: request.siteId } : {}),
        }),
      );
    } catch (err) {
      this.agenda.set(null);
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
    } finally {
      this.loading.set(false);
    }
  }
}
