import { ChangeDetectionStrategy, Component, ElementRef, inject, Injector, input, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { problemCode, problemExtension } from '@healthy/shared/http';
import { NoticeComponent } from '@healthy/shared/ui';

import { BookingPeople, Person } from '../../core/booking-people';
import { focusAfterRender } from '../../core/focus';

/** Refus que le patient lève lui-même avant de réessayer : consentement (US-005 c1) ou profil incomplet (US-003 c1). */
export interface BookingRefusal {
  code: 'consent_required' | 'profile_incomplete';
  /** Champs manquants ; vide : profil pas encore connu du service des rendez-vous. */
  missingFields: string[];
  /** Personne concernée par la demande refusée ; absente ou inconnue : le titulaire du compte. */
  person: Person | undefined;
}

/** Refus à expliquer d'après l'erreur d'une réservation, d'un déplacement ou d'une inscription ; `null` pour toute autre erreur. */
export function bookingRefusal(err: unknown, patientId: string | undefined, people: Person[]): BookingRefusal | null {
  const code = problemCode(err);
  if (code !== 'appointment.consent_required' && code !== 'appointment.profile_incomplete') {
    return null;
  }
  return {
    code: code === 'appointment.consent_required' ? 'consent_required' : 'profile_incomplete',
    missingFields: problemExtension<string>(err, 'missingFields'),
    person: people.find((p) => p.id === patientId),
  };
}

/**
 * Encadré d'un refus de consentement ou de profil : message, champs manquants et accès direct à l'écran où le patient agit
 * lui-même (rien n'est rétabli ni modifié à sa place). Il reçoit le focus à son apparition.
 */
@Component({
  selector: 'hy-booking-refusal',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent],
  template: `
    <app-ui-notice severity="warning" [role]="'alert'">
      <div class="refusal__body" tabindex="-1">
        @if (refusal().code === 'consent_required') {
          <p>{{ 'errors.appointment.consent_required' | transloco }}</p>
          <p>{{ 'appointments.refusal.consentRetry' | transloco }}</p>
          <a mat-stroked-button class="refusal__consents" routerLink="/consents">{{ 'appointments.refusal.consentLink' | transloco }}</a>
        } @else {
          @if (refusal().missingFields.length === 0) {
            <p>{{ 'appointments.refusal.unknownProfile' | transloco }}</p>
          } @else {
            <p>{{ 'errors.appointment.profile_incomplete' | transloco }}</p>
            <p>{{ 'appointments.refusal.missingTitle' | transloco }}</p>
            <ul class="refusal__fields">
              @for (field of refusal().missingFields; track field) {
                <li>{{ 'profile.fields.' + field | transloco }}</li>
              }
            </ul>
          }
          @if (dependent(); as person) {
            @if (!person.legalRepresentative) {
              <p>{{ 'appointments.refusal.carer' | transloco }}</p>
            }
            <a mat-stroked-button class="refusal__dependent" routerLink="/dependents" (click)="focusDependent(person.id)">{{
              (person.legalRepresentative && refusal().missingFields.length > 0 ? 'appointments.refusal.dependentLink' : 'appointments.refusal.dependentView') | transloco
            }}</a>
          } @else {
            <a mat-stroked-button class="refusal__profile" routerLink="/profile">{{
              (refusal().missingFields.length > 0 ? 'appointments.refusal.profileLink' : 'appointments.refusal.profileView') | transloco
            }}</a>
          }
        }
      </div>
    </app-ui-notice>
  `,
  styles: `
    :host {
      display: block;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingRefusalComponent implements OnInit {
  private readonly people = inject(BookingPeople);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  readonly refusal = input.required<BookingRefusal>();

  ngOnInit(): void {
    focusAfterRender(this.injector, this.host, '.refusal__body');
  }

  /** Le proche concerné, `undefined` pour le titulaire. */
  protected dependent(): Person | undefined {
    const person = this.refusal().person;
    return person?.self === false ? person : undefined;
  }

  protected focusDependent(id: string): void {
    this.people.focusDependentId = id;
  }
}
