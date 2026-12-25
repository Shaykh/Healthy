import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  Api,
  bookAppointment,
  BookingConditions,
  BookingInput,
  getBookingConditions,
  getProfessionalPublicProfile,
  getWaitlistOffer,
  ProfessionalPublicProfile,
  Slot,
} from '@healthy/shared/api';
import { httpErrorDetail, problemCode, problemExtension } from '@healthy/shared/http';
import { abidjanDateLong, abidjanTime, NoticeComponent, PageHeaderComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { BookingPeople } from '../../../core/booking-people';
import { IntentKeys } from '../../../core/intent-keys';
import { orEmpty } from '../../../core/text';
import { BookingRefusal, bookingRefusal, BookingRefusalComponent } from '../booking-refusal.component';

/** Créneau choisi à réserver. */
interface Choice {
  professionalId: string;
  siteId: string;
  actId: string;
  start: string;
  slotId: string;
}

const PARAMS = ['professionalId', 'siteId', 'actId', 'start', 'slotId'] as const;
const SCOPE = 'book';

/**
 * Récapitulatif et confirmation (US-031, US-032) : patient (soi ou proche), praticien, lieu, heure d'Abidjan, tarif, paiement sur
 * place et conditions d'annulation, puis réservation. Le choix vient de l'adresse (il survit ainsi à la connexion) ou d'une offre de
 * la liste d'attente (`/rendez-vous/offre/:offerId`, lien du SMS, US-037). Créneau pris entre-temps : les suivants sont proposés.
 */
@Component({
  selector: 'hy-booking',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, BookingRefusalComponent, NoticeComponent, PageHeaderComponent],
  template: `
    <app-ui-page-header [title]="(offerId ? 'appointments.booking.offerTitle' : 'appointments.booking.title') | transloco" />

    @if (loading()) {
      <p class="booking__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else if (missing()) {
      <app-ui-notice severity="warning" class="booking__missing">{{ 'appointments.booking.missing' | transloco }}</app-ui-notice>
      <div class="actions"><a mat-stroked-button routerLink="/search">{{ 'appointments.booking.search' | transloco }}</a></div>
    } @else if (loadError(); as message) {
      <app-ui-notice severity="danger" class="booking__error">{{ message }}</app-ui-notice>
      <div class="actions">
        @if (retryable()) {
          <button mat-stroked-button type="button" class="booking__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button>
        }
        <a mat-stroked-button class="booking__appointments" routerLink="/rendez-vous">{{ 'appointments.booking.mine' | transloco }}</a>
      </div>
    } @else {
      @if (expiresAt(); as expiry) {
        <app-ui-notice severity="info" class="booking__offer-expiry">{{ 'appointments.booking.offerExpiry' | transloco: { time: time(expiry) } }}</app-ui-notice>
      }
      <section class="panel booking__summary">
        <label class="field">
          <span>{{ 'appointments.personLabel' | transloco }}</span>
          <select class="booking__patient" (change)="choosePerson($any($event.target).value)">
            @for (person of people.people(); track person.id) {
              <option [value]="person.id" [selected]="person.id === patientId()">{{ person.self ? people.label(person.id) + ' (' + person.name + ')' : person.name }}</option>
            }
          </select>
        </label>
        <dl>
          <dt>{{ 'appointments.booking.practitioner' | transloco }}</dt>
          <dd class="booking__practitioner">{{ practitioner() }}</dd>
          <dt>{{ 'appointments.booking.place' | transloco }}</dt>
          <dd class="booking__place">{{ place() }}</dd>
          <dt>{{ 'appointments.booking.when' | transloco }}</dt>
          <dd class="booking__when">{{ when() }}</dd>
          @if (conditions(); as c) {
            <dt>{{ 'directory.professional.actLabel' | transloco }}</dt>
            <dd class="booking__act">{{ c.actLabel }}</dd>
            <dt>{{ 'appointments.paymentTitle' | transloco }}</dt>
            <dd>
              <span class="booking__fee">{{ 'appointments.fee' | transloco: { fee: c.feeXof } }}</span>
              ·
              <span class="booking__payment">{{ 'appointments.onSite' | transloco }}</span>
            </dd>
            <dt>{{ 'appointments.booking.cancellationTitle' | transloco }}</dt>
            <dd class="booking__cancellation">{{ 'appointments.booking.cancellation' | transloco: { hours: c.freeCancellationHours } }}</dd>
          }
        </dl>
      </section>

      @if (taken()) {
        <section class="panel booking__taken" role="alert">
          <p><strong>{{ 'errors.appointment.slot_unavailable' | transloco }}</strong></p>
          @if (alternatives().length > 0) {
            <p>{{ 'appointments.booking.alternatives' | transloco }}</p>
            <div class="actions">
              @for (alternative of alternatives(); track alternative.id) {
                <button mat-stroked-button type="button" class="booking__alternative" (click)="choose(alternative)">{{ slotText(alternative) }}</button>
              }
            </div>
          } @else {
            <p>{{ 'appointments.booking.noAlternative' | transloco }}</p>
          }
        </section>
      } @else {
        @if (actionError(); as message) {
          <app-ui-notice severity="danger" class="booking__action-error">{{ message }}</app-ui-notice>
        }
        @if (refusal(); as r) {
          <hy-booking-refusal class="refusal" [refusal]="r" />
        }
        <div class="actions">
          <button mat-flat-button type="button" class="booking__confirm" [disabled]="busy()" (click)="confirm()">{{ 'appointments.booking.confirm' | transloco }}</button>
        </div>
      }
      <div class="actions">
        <a mat-button [routerLink]="['/directory/professionals', choice().professionalId]">{{ 'appointments.booking.backToProfile' | transloco }}</a>
      </div>
    }
  `,
  styleUrl: '../appointments.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly intents = inject(IntentKeys);
  protected readonly people = inject(BookingPeople);

  protected readonly offerId = this.route.snapshot.paramMap.get('offerId');
  protected readonly choice = signal<Choice>({ professionalId: '', siteId: '', actId: '', start: '', slotId: '' });
  protected readonly patientId = signal('');
  protected readonly profile = signal<ProfessionalPublicProfile | null>(null);
  protected readonly conditions = signal<BookingConditions | null>(null);
  protected readonly expiresAt = signal('');
  /** L'offre est abandonnée dès qu'un autre créneau est choisi. */
  private waitlistOfferId = this.offerId;
  private offerNames = { practitioner: '', site: '' };

  protected readonly loading = signal(true);
  protected readonly missing = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly retryable = signal(false);
  protected readonly busy = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly refusal = signal<BookingRefusal | null>(null);
  protected readonly taken = signal(false);
  protected readonly alternatives = signal<Slot[]>([]);

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.loadError.set(null);
    try {
      let patientId = '';
      if (this.offerId) {
        const offer = await this.api.invoke(getWaitlistOffer, { offerId: this.offerId });
        this.choice.set(offer.slot as Choice);
        this.expiresAt.set(offer.expiresAt);
        this.offerNames = { practitioner: orEmpty(offer.professionalDisplayName), site: orEmpty(offer.siteName) };
        patientId = offer.patientId;
      } else {
        const query = this.route.snapshot.queryParamMap;
        if (PARAMS.some((name) => !query.get(name))) {
          this.missing.set(true);
          return;
        }
        this.choice.set(Object.fromEntries(PARAMS.map((name) => [name, query.get(name)])) as unknown as Choice);
      }
      const { professionalId, siteId, actId } = this.choice();
      const [profile, conditions] = await Promise.all([
        this.api.invoke(getProfessionalPublicProfile, { professionalId }),
        this.api.invoke(getBookingConditions, { professionalId, siteId, actId }),
        this.people.load(),
      ]);
      this.profile.set(profile);
      this.conditions.set(conditions);
      const chosen = this.people.chosen;
      const restored = chosen?.slotId === this.choice().slotId ? this.people.people().find((p) => p.id === chosen.patientId)?.id : undefined;
      this.patientId.set(restored || patientId || orEmpty(this.people.people()[0]?.id));
    } catch (err) {
      this.loadError.set(httpErrorDetail(err, this.transloco));
      const code = problemCode(err);
      this.retryable.set(!code?.startsWith('appointment.'));
    } finally {
      this.loading.set(false);
    }
  }

  /** Choix de la personne : le refus précédent ne la concerne plus. */
  protected choosePerson(patientId: string): void {
    this.patientId.set(patientId);
    this.people.chosen = { slotId: this.choice().slotId, patientId };
    this.refusal.set(null);
    this.actionError.set(null);
  }

  protected practitioner(): string {
    return this.profile()?.displayName ?? this.offerNames.practitioner;
  }

  /** Nom du lieu, établissement et adresse publiés par la fiche. */
  protected place(): string {
    const site = this.profile()?.practiceSites?.find((s) => s.id === this.choice().siteId);
    return [site?.name ?? this.offerNames.site, site?.establishmentName, site?.addressLine, site?.landmark].filter((part) => !!part).join(', ');
  }

  protected when(): string {
    return this.dateTime(this.choice().start);
  }

  protected time(iso: string): string {
    return abidjanTime(iso, this.transloco.getActiveLang());
  }

  protected slotText(slot: Slot): string {
    return this.dateTime(slot.start as string);
  }

  /** Remplace le créneau par une des alternatives ; l'adresse suit, pour survivre à un rechargement. */
  protected async choose(slot: Slot): Promise<void> {
    this.choice.update((c) => ({ ...c, siteId: slot.siteId as string, start: slot.start as string, slotId: slot.id as string }));
    this.waitlistOfferId = null;
    this.expiresAt.set('');
    this.taken.set(false);
    this.alternatives.set([]);
    this.actionError.set(null);
    this.refusal.set(null);
    if (!this.offerId) {
      await this.router.navigate([], { relativeTo: this.route, queryParams: this.choice(), replaceUrl: true });
    }
  }

  protected async confirm(): Promise<void> {
    const self = this.people.people().find((p) => p.self)?.id;
    const body: BookingInput = {
      ...this.choice(),
      paymentMode: 'on_site',
      ...(this.patientId() !== self ? { patientId: this.patientId() } : {}),
      ...(this.waitlistOfferId ? { waitlistOfferId: this.waitlistOfferId } : {}),
    };
    this.busy.set(true);
    this.actionError.set(null);
    this.refusal.set(null);
    try {
      const booked = await this.api.invoke(bookAppointment, { 'Idempotency-Key': this.intents.keyFor(SCOPE, body), body });
      this.intents.settle(SCOPE);
      this.people.chosen = null;
      this.feedback.success('appointments.booking.booked', { code: booked.code });
      await this.router.navigate(['/rendez-vous', booked.id], { replaceUrl: true });
    } catch (err) {
      this.intents.settle(SCOPE, err);
      const refusal = bookingRefusal(err, this.patientId(), this.people.people());
      if (refusal) {
        this.refusal.set(refusal);
      } else if (problemCode(err) === 'appointment.slot_unavailable') {
        this.alternatives.set(problemExtension<Slot>(err, 'alternatives'));
        this.taken.set(true);
      } else {
        const message = httpErrorDetail(err, this.transloco);
        this.actionError.set(message);
        this.feedback.error(message);
      }
    } finally {
      this.busy.set(false);
    }
  }

  private dateTime(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }
}
