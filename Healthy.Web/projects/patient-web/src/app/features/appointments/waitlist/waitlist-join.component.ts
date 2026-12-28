import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, joinWaitlist, WaitlistInput } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { httpErrorDetail } from '@healthy/shared/http';
import { abidjanDayKey, addDays, dayStartIso, NoticeComponent } from '@healthy/shared/ui';

import { BookingPeople } from '../../../core/booking-people';
import { IntentKeys } from '../../../core/intent-keys';
import { BookingRefusal, bookingRefusal, BookingRefusalComponent } from '../booking-refusal.component';

const SCOPE = 'waitlist';

/**
 * Inscription sur la liste d'attente d'un praticien (US-037, RG-040), proposée quand aucun créneau n'est libre : pour soi ou un
 * proche, avec une fenêtre souhaitée facultative (jours d'Abidjan, fin incluse). Une visiteuse sans compte est d'abord invitée à se
 * connecter et revient sur la page.
 */
@Component({
  selector: 'hy-waitlist-join',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, BookingRefusalComponent, NoticeComponent],
  template: `
    @if (done()) {
      <app-ui-notice severity="success" class="join__done">
        {{ 'appointments.waitlist.joined' | transloco }}
        <a routerLink="/rendez-vous">{{ 'appointments.waitlist.seeMine' | transloco }}</a>
      </app-ui-notice>
    } @else if (!open()) {
      @if (error(); as message) {
        <app-ui-notice severity="danger" class="join__error">{{ message }}</app-ui-notice>
      }
      <button mat-stroked-button type="button" class="join__open" (click)="start()">{{ 'appointments.waitlist.join' | transloco }}</button>
    } @else if (people.people().length === 0) {
      <app-ui-notice severity="info" class="join__incomplete">
        {{ 'appointments.waitlist.completeFirst' | transloco }}
        <a routerLink="/onboarding/profile">{{ 'appointments.waitlist.completeLink' | transloco }}</a>
      </app-ui-notice>
    } @else {
      <form class="panel join__form" (submit)="submit($event, patient.value, from.value, to.value)" novalidate>
        <label class="field">
          <span>{{ 'appointments.personLabel' | transloco }}</span>
          <select #patient class="join__patient" (change)="refusal.set(null)">
            @for (person of people.people(); track person.id) {
              <option [value]="person.self ? '' : person.id">{{ person.self ? people.label(person.id) : person.name }}</option>
            }
          </select>
        </label>
        <label class="field">
          <span>{{ 'appointments.waitlist.from' | transloco }}</span>
          <input #from type="date" class="join__from" />
        </label>
        <label class="field">
          <span>{{ 'appointments.waitlist.to' | transloco }}</span>
          <input #to type="date" class="join__to" />
        </label>
        @if (error(); as message) {
          <app-ui-notice severity="danger" class="join__error">{{ message }}</app-ui-notice>
        }
        @if (refusal(); as r) {
          <hy-booking-refusal class="refusal" [refusal]="r" />
        }
        <div class="actions">
          <button mat-flat-button type="submit" [disabled]="busy()">{{ 'appointments.waitlist.submit' | transloco }}</button>
          <button mat-button type="button" class="join__cancel" (click)="open.set(false)">{{ 'appointments.waitlist.cancel' | transloco }}</button>
        </div>
      </form>
    }
  `,
  styleUrl: '../appointments.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WaitlistJoinComponent {
  private readonly api = inject(Api);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly intents = inject(IntentKeys);
  protected readonly people = inject(BookingPeople);

  readonly professionalId = input.required<string>();

  protected readonly open = signal(false);
  protected readonly busy = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly refusal = signal<BookingRefusal | null>(null);

  protected async start(): Promise<void> {
    if (!this.auth.isLoggedIn()) {
      this.auth.login(this.router.url);
      return;
    }
    this.error.set(null);
    try {
      await this.people.load();
      this.open.set(true);
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }

  protected async submit(event: Event, patientId: string, from: string, to: string): Promise<void> {
    event.preventDefault();
    const today = abidjanDayKey(new Date().toISOString());
    if (to && (to < today || to < from)) {
      this.error.set(this.transloco.translate('errors.appointment.invalid_waitlist_window'));
      return;
    }
    const body: WaitlistInput = {
      professionalId: this.professionalId(),
      ...(patientId ? { patientId } : {}),
      ...(from ? { wantedFrom: dayStartIso(from) } : {}),
      ...(to ? { wantedTo: dayStartIso(addDays(to, 1)) } : {}),
    };
    this.busy.set(true);
    this.error.set(null);
    this.refusal.set(null);
    try {
      await this.api.invoke(joinWaitlist, { 'Idempotency-Key': this.intents.keyFor(SCOPE, body), body });
      this.intents.settle(SCOPE);
      this.done.set(true);
    } catch (err) {
      this.intents.settle(SCOPE, err);
      const self = this.people.people().find((p) => p.self)?.id;
      const refusal = bookingRefusal(err, patientId || self, this.people.people());
      if (refusal) {
        this.refusal.set(refusal);
      } else {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
