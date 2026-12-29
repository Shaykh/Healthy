import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Appointment, listMyAppointments } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { AppointmentCardComponent, EmptyStateComponent, NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

import { BookingPeople } from '../../../core/booking-people';
import { WaitlistEntriesComponent } from '../waitlist/waitlist-entries.component';

const PAGE_SIZE = 20;
type Scope = 'upcoming' | 'past';

/** Liste chargée d'une portée : éléments cumulés, dernière page lue et total. */
interface Loaded {
  items: Appointment[];
  page: number;
  total: number;
}

const EMPTY: Loaded = { items: [], page: 0, total: 0 };

/**
 * « Mes rendez-vous » (US-034) : à venir puis passés et annulés, les miens et ceux de mes proches, regroupés par personne (et
 * filtrables), avec la liste d'attente. Sans rendez-vous, une invitation à chercher.
 */
@Component({
  selector: 'hy-my-appointments',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, AppointmentCardComponent, EmptyStateComponent, NoticeComponent, PageHeaderComponent, WaitlistEntriesComponent],
  template: `
    <app-ui-page-header [title]="'appointments.mine.title' | transloco" [intro]="'appointments.mine.intro' | transloco" />

    @if (people.people().length > 1) {
      <label class="field">
        <span>{{ 'appointments.personLabel' | transloco }}</span>
        <select class="mine__person" (change)="filter($any($event.target).value)">
          <option value="">{{ 'appointments.everyone' | transloco }}</option>
          @for (person of people.people(); track person.id) {
            <option [value]="person.id">{{ people.label(person.id) }}</option>
          }
        </select>
      </label>
    }

    @if (error(); as message) {
      <app-ui-notice severity="danger" class="mine__error">{{ message }}</app-ui-notice>
      <div class="actions"><button mat-stroked-button type="button" class="mine__retry" (click)="reload()">{{ 'directory.common.retry' | transloco }}</button></div>
    }
    @if (loading()) {
      <p class="mine__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else if (!error()) {
      @for (scope of scopes; track scope) {
        <section class="mine__section">
          <h2>{{ 'appointments.mine.' + scope | transloco }}</h2>
          @for (group of groups(scope); track group.id) {
            <h3>{{ people.label(group.id) }}</h3>
            @for (appointment of group.items; track appointment.id) {
              <app-ui-appointment-card
                class="mine__card"
                [appointment]="appointment"
                [practitionerLink]="appointment.professionalId ? ['/directory/professionals', appointment.professionalId] : undefined"
                [siteLink]="appointment.establishmentId ? ['/directory/establishments', appointment.establishmentId] : undefined"
              >
                @if (appointment.status === 'pending_payment') {
                  <a mat-flat-button class="mine__pay" [routerLink]="['/rendez-vous', appointment.id, 'paiement']">{{ 'appointments.online.pay' | transloco }}</a>
                }
                <a mat-stroked-button class="mine__open" [routerLink]="['/rendez-vous', appointment.id]">{{ 'appointments.mine.detail' | transloco }}</a>
              </app-ui-appointment-card>
            }
          } @empty {
            <app-ui-empty-state icon="event_available" [message]="(scope === 'upcoming' ? 'appointments.mine.emptyUpcoming' : 'appointments.mine.emptyPast') | transloco">
              @if (scope === 'upcoming') {
                <a mat-flat-button class="mine__search" routerLink="/search">{{ 'appointments.mine.search' | transloco }}</a>
              }
            </app-ui-empty-state>
          }
          @if (list(scope).items.length < list(scope).total) {
            <button mat-button type="button" class="mine__more" (click)="more(scope)">{{ 'appointments.mine.more' | transloco }}</button>
          }
        </section>
      }
    }
    <hy-waitlist-entries />
  `,
  styleUrl: '../appointments.scss',
  styles: `
    .mine__card {
      display: block;
      margin-block-end: var(--hy-space-8);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyAppointmentsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  protected readonly people = inject(BookingPeople);

  protected readonly scopes: readonly Scope[] = ['upcoming', 'past'];
  protected readonly upcoming = signal<Loaded>(EMPTY);
  protected readonly past = signal<Loaded>(EMPTY);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  private personId = '';

  ngOnInit(): Promise<void> {
    return this.reload();
  }

  protected list(scope: Scope): Loaded {
    return scope === 'upcoming' ? this.upcoming() : this.past();
  }

  /** Rendez-vous d'une portée regroupés par personne, dans l'ordre de première apparition. */
  protected groups(scope: Scope): { id: string; items: Appointment[] }[] {
    const groups = new Map<string, Appointment[]>();
    for (const appointment of this.list(scope).items) {
      const id = appointment.patientId as string;
      groups.set(id, [...(groups.get(id) ?? []), appointment]);
    }
    return Array.from(groups, ([id, items]) => ({ id, items }));
  }

  protected async filter(personId: string): Promise<void> {
    this.personId = personId;
    await this.reload();
  }

  protected async reload(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      await this.people.load();
      await Promise.all(this.scopes.map((scope) => this.read(scope, 1)));
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  protected async more(scope: Scope): Promise<void> {
    try {
      await this.read(scope, this.list(scope).page + 1);
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }

  private async read(scope: Scope, page: number): Promise<void> {
    const result = await this.api.invoke(listMyAppointments, {
      scope,
      page,
      pageSize: PAGE_SIZE,
      ...(this.personId ? { patientId: this.personId } : {}),
    });
    const target = scope === 'upcoming' ? this.upcoming : this.past;
    target.set({ items: page === 1 ? result.items : [...target().items, ...result.items], page, total: result.totalCount });
  }
}
