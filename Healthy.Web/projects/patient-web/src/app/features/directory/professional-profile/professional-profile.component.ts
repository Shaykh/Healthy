import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, BookingConditions, getBookingConditions, getProfessionalPublicProfile, listAvailableSlots, ProfessionalPublicProfile, Slot } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { httpErrorDetail, problemCode } from '@healthy/shared/http';
import { abidjanDayKey, abidjanDayLabel, abidjanTime, addDays, dayStartIso, FORM_FIELD_DEFAULTS, NoticeComponent, SlotPickerComponent, StatusBadgeComponent, XofPipe } from '@healthy/shared/ui';

import { ReducedData } from '../../../core/reduced-data';
import { onlineTerms } from '../../appointments/online-terms';
import { WaitlistJoinComponent } from '../../appointments/waitlist/waitlist-join.component';
import { DirectoryReferentials } from '../directory-referentials';
import { RecordActionsComponent } from '../record-actions/record-actions.component';
import { SiteCardComponent } from '../site-card/site-card.component';

/** Horizon de réservation maximal d'un établissement (`EstablishmentSettings.bookingHorizonDays`, 180 jours). */
const MAX_BOOKING_HORIZON_DAYS = 180;

/** Jour d'Abidjan courant (`AAAA-MM-JJ`). */
const todayKey = (): string => abidjanDayKey(new Date().toISOString());

/**
 * Fiche publique d'un praticien (US-023, RG-025, RG-026) : badge « vérifié », spécialités, actes avec durée, tarif, acompte et
 * prise en charge CMU, tarif « à partir de », lieux de chaque établissement, moyens de paiement, favori et partage. Créneaux (US-030,
 * D10) : choix de l'acte, puis des jours (7, ou 3 en mode « données réduites ») et des créneaux, en heure d'Abidjan ; le choix d'un
 * créneau montre les conditions (RG-036) puis mène au récapitulatif (US-031) ; sans créneau libre, la liste d'attente est proposée
 * (US-037), sauf si aucun lieu ne se réserve en ligne. Hors connexion, aucun créneau n'est demandé ni conservé (il serait faux).
 * Fiche non publiée : message traduit (`directory.not_found`).
 */
@Component({
  selector: 'hy-professional-profile',
  imports: [
    XofPipe,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    NoticeComponent,
    SlotPickerComponent,
    StatusBadgeComponent,
    RecordActionsComponent,
    SiteCardComponent,
    WaitlistJoinComponent,
  ],
  template: `
    <section class="professional">
      @if (loading()) {
        <p class="professional__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
      } @else if (notFound()) {
        <app-ui-notice severity="warning" class="professional__not-found">{{ notFoundMessage() }}</app-ui-notice>
        <a mat-stroked-button class="professional__back" routerLink="/search">{{ 'directory.professional.backToSearch' | transloco }}</a>
      } @else if (error(); as message) {
        <app-ui-notice severity="danger" class="professional__error">
          {{ message }}
          <button mat-button type="button" class="professional__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button>
        </app-ui-notice>
      } @else if (profile(); as p) {
        <header class="professional__header">
          <h1 class="professional__title">{{ p.displayName }}</h1>
          @if (p.verified) {
            <app-ui-status-badge class="professional__verified" severity="success" [label]="'directory.common.verifiedTitle' | transloco" />
          }
          @if (specialties()) {
            <p class="professional__specialties">{{ specialties() }}</p>
          }
          @if (p.feeMinXof !== undefined) {
            <p class="professional__fee-from">{{ 'directory.professional.feeFrom' | transloco: { fee: (p.feeMinXof | xof) } }}</p>
          }
          <hy-record-actions kind="professional" [recordId]="p.id ?? ''" />
        </header>

        @if (p.bio) {
          <section class="professional__about">
            <h2>{{ 'directory.professional.about' | transloco }}</h2>
            <p class="professional__bio">{{ p.bio }}</p>
          </section>
        }

        <section class="professional__acts-section">
          <h2>{{ 'directory.professional.acts' | transloco }}</h2>
          @if ((p.acts ?? []).length === 0) {
            <p class="professional__acts-empty">{{ 'directory.professional.actsEmpty' | transloco }}</p>
          } @else {
            <ul class="professional__acts">
              @for (act of p.acts; track act.id) {
                <li class="professional__act">
                  <span class="professional__act-label">{{ act.label }}</span>
                  @if (act.durationMinutes !== undefined) {
                    <span>{{ 'directory.professional.actDuration' | transloco: { minutes: act.durationMinutes } }}</span>
                  }
                  <span class="professional__act-fee">{{ 'directory.professional.actFee' | transloco: { fee: (act.feeXof | xof) } }}</span>
                  @if (act.depositXof) {
                    <span class="professional__act-deposit">{{ 'directory.professional.actDeposit' | transloco: { fee: (act.depositXof | xof) } }}</span>
                  }
                  @if (act.cmuCovered) {
                    <app-ui-status-badge class="professional__act-cmu" severity="info" [label]="'directory.professional.actCmu' | transloco" />
                  }
                </li>
              }
            </ul>
          }
        </section>

        <section class="professional__slots" [attr.aria-label]="'directory.professional.slotsTitle' | transloco">
          <h2>{{ 'directory.professional.slotsTitle' | transloco }}</h2>
          @if (bookableActs().length > 1) {
            <mat-form-field class="professional__act-field">
              <mat-label>{{ 'directory.professional.actLabel' | transloco }}</mat-label>
              <select matNativeControl class="professional__act-select" [value]="selectedActId() ?? ''" (change)="chooseAct($any($event.target).value)">
                <option value="">{{ 'directory.professional.chooseAct' | transloco }}</option>
                @for (act of bookableActs(); track act.id) {
                  <option [value]="act.id">{{ act.label }}</option>
                }
              </select>
            </mat-form-field>
          }
          @if (bookableActs().length === 1) {
            <!-- Acte unique choisi d'office (ANO-15-007) : il est nommé, faute de liste. -->
            <p class="professional__single-act">{{ 'directory.professional.singleAct' | transloco: { act: bookableActs()[0].label } }}</p>
          }
          @if (bookableActs().length === 0) {
            <p class="professional__slots-none">{{ 'directory.professional.slotsNoAct' | transloco }}</p>
          } @else if (!selectedActId()) {
            <p class="professional__choose-act">{{ 'directory.professional.chooseAct' | transloco }}</p>
          } @else if (!online()) {
            <app-ui-notice severity="warning" class="professional__slots-offline">{{ 'directory.professional.slotsOffline' | transloco }}</app-ui-notice>
          } @else if (slotsError(); as message) {
            <app-ui-notice severity="danger" class="professional__slots-error">
              {{ message }}
              <button mat-button type="button" class="professional__slots-retry" (click)="loadSlots()">{{ 'directory.common.retry' | transloco }}</button>
            </app-ui-notice>
          } @else {
            <app-ui-slot-picker [slots]="slots()" [from]="windowFrom()" [days]="days()" [loading]="slotsLoading()"
              [canGoBack]="canGoBack()" [canGoForward]="canGoForward()"
              (slotSelected)="selectSlot($event)" (previousWindow)="moveWindow(-1)" (nextWindow)="moveWindow(1)"
            />
            @if (selectedSlot(); as slot) {
              <p class="professional__selected-slot" role="status">{{ selectedSlotText(slot) }}</p>
              @if (conditions(); as c) {
                <div class="professional__conditions">
                  <h3>{{ 'directory.professional.conditionsTitle' | transloco }}</h3>
                  @if (onlineTerms(c); as t) {
                    <p>
                      {{ 'appointments.fee' | transloco: { fee: (c.feeXof | xof) } }} ·
                      {{ (c.paymentModes.includes('on_site') ? 'appointments.online.either' : 'appointments.online.onlineOnly') | transloco }}
                    </p>
                    <p>{{ t.amountKey | transloco: { amount: (t.params.amount | xof), hours: t.params.hours } }}</p>
                    @if (t.depositNote) {
                      <p>{{ 'appointments.online.depositNote' | transloco }}</p>
                    }
                    <p>{{ t.fateKey | transloco: { amount: (t.params.amount | xof), hours: t.params.hours } }}</p>
                  } @else {
                    <p>{{ 'appointments.fee' | transloco: { fee: (c.feeXof | xof) } }} · {{ 'appointments.onSite' | transloco }}</p>
                    <p>{{ 'appointments.booking.cancellation' | transloco: { hours: c.freeCancellationHours } }}</p>
                  }
                </div>
                @if (signInNeeded()) {
                  <p class="professional__sign-in">{{ 'directory.professional.bookingSignIn' | transloco }}</p>
                }
                <a mat-flat-button class="professional__book" routerLink="/rendez-vous/reserver" [queryParams]="bookingParams(slot)">{{ 'directory.professional.book' | transloco }}</a>
              }
              @if (conditionsError(); as message) {
                <app-ui-notice severity="danger" class="professional__conditions-error">{{ message }}</app-ui-notice>
              }
            }
            @if (unavailable()) {
              <app-ui-notice severity="info" class="professional__unavailable">{{ 'directory.professional.bookingUnavailable' | transloco }}</app-ui-notice>
            } @else if (noFreeSlot()) {
              <hy-waitlist-join [professionalId]="p.id ?? ''" />
            }
          }
        </section>

        <section class="professional__sites">
          <h2>{{ 'directory.professional.sites' | transloco }}</h2>
          @for (site of p.practiceSites; track site.id) {
            <hy-site-card [site]="site" [establishmentLink]="true" />
          } @empty {
            <p>{{ 'directory.professional.sitesEmpty' | transloco }}</p>
          }
        </section>

        @if ((p.acceptedPaymentMeans ?? []).length > 0) {
          <section class="professional__payment">
            <h2>{{ 'directory.professional.paymentMeans' | transloco }}</h2>
            <ul>
              @for (means of p.acceptedPaymentMeans; track means) {
                <li>{{ 'directory.payment.' + means | transloco }}</li>
              }
            </ul>
          </section>
        }
      }
    </section>
  `,
  styles: `
    .professional {
      max-inline-size: 56rem;
      margin: 0 auto;
    }

    .professional__title {
      margin: 0 0 var(--hy-space-8);
      font-family: var(--hy-font-family-brand);
      font-weight: var(--hy-font-weight-bold);
      font-size: 2rem;
      color: var(--hy-color-text-primary);
    }

    .professional__specialties {
      margin: var(--hy-space-8) 0;
      color: var(--hy-color-text-secondary);
    }

    .professional__fee-from {
      margin: 0 0 var(--hy-space-12);
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__acts {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-12);
      padding: 0;
      list-style: none;
    }

    .professional__act {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .professional__act-label {
      flex: 1 1 12rem;
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__slots {
      margin-block: var(--hy-space-16);
    }

    .professional__act-field,
    .professional__single-act {
      margin-block-end: var(--hy-space-16);
    }

    /* Libellé d'acte lisible en entier : toute la largeur, plafonnée (ANO-16-006). */
    .professional__act-field {
      inline-size: 100%;
      max-inline-size: 36rem;
    }

    .professional__single-act {
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__selected-slot {
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__conditions {
      margin-block-end: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .professional__sites {
      display: grid;
      gap: var(--hy-space-12);
    }
  `,
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfessionalProfileComponent {
  protected readonly onlineTerms = onlineTerms;
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly transloco = inject(TranslocoService);
  private readonly referentials = inject(DirectoryReferentials);
  private readonly reducedData = inject(ReducedData);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly profile = signal<ProfessionalPublicProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notFoundMessage = signal('');
  protected readonly specialties = computed(() =>
    (this.profile()?.specialties ?? []).map((code) => this.referentials.label('specialties', code)).join(', '),
  );

  protected readonly selectedActId = signal<string | null>(null);
  protected readonly slots = signal<Slot[]>([]);
  protected readonly slotsLoading = signal(false);
  protected readonly slotsError = signal<string | null>(null);
  protected readonly selectedSlot = signal<Slot | null>(null);
  protected readonly conditions = signal<BookingConditions | null>(null);
  protected readonly conditionsError = signal<string | null>(null);
  /** Aucun lieu (ou le créneau choisi) ne se réserve en ligne (D5, `appointment.not_bookable`). */
  protected readonly unavailable = signal(false);
  /** Aucun créneau libre sur la fenêtre et au moins un lieu réservable : la liste d'attente est proposée. */
  protected readonly noFreeSlot = signal(false);
  protected readonly online = signal(navigator.onLine);
  /** 3 jours en mode « données réduites », 7 sinon (D10). */
  /** Actes réservables en ligne (D10) : seuls ceux-là proposent des créneaux. */
  protected readonly bookableActs = computed(() => (this.profile()?.acts ?? []).filter((a) => a.onlineBooking));

  protected readonly days = computed(() => (this.reducedData.enabled() ? 3 : 7));
  protected readonly windowFrom = signal(abidjanDayKey(new Date().toISOString()));
  /** La fenêtre ne recule pas avant aujourd'hui (ANO-15-004). */
  protected readonly canGoBack = computed(() => this.windowFrom() > todayKey());
  /** La fenêtre n'avance pas au-delà de l'horizon maximal d'un établissement : le serveur applique ensuite le sien (RG-030). */
  protected readonly canGoForward = computed(() => addDays(this.windowFrom(), this.days()) < addDays(todayKey(), MAX_BOOKING_HORIZON_DAYS));

  private id = '';
  private slotsRequest = 0;
  /** Fenêtre (en jours) de la dernière lecture : le basculement des données réduites ne relit que si elle change. */
  private loadedDays = this.reducedData.enabled() ? 3 : 7;

  constructor() {
    void this.referentials.load();
    const goOnline = (): void => {
      this.online.set(true);
      void this.loadSlots();
    };
    const goOffline = (): void => {
      // Hors connexion : aucun créneau n'est conservé, il serait faux.
      this.online.set(false);
      this.slots.set([]);
      this.clearChoice();
    };
    window.addEventListener('online', goOnline);
    window.addEventListener('offline', goOffline);
    this.destroyRef.onDestroy(() => {
      window.removeEventListener('online', goOnline);
      window.removeEventListener('offline', goOffline);
    });
    // Le passage de 7 à 3 jours (ou l'inverse) relit la fenêtre.
    effect(() => {
      const days = this.days();
      untracked(() => {
        if (days !== this.loadedDays) {
          void this.loadSlots();
        }
      });
    });
    this.route.paramMap.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe((params) => {
      this.id = params.get('id') as string;
      this.selectedActId.set(null);
      this.windowFrom.set(todayKey());
      this.slots.set([]);
      this.clearChoice();
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.notFound.set(false);
    this.error.set(null);
    this.profile.set(null);
    try {
      const profile = await this.api.invoke(getProfessionalPublicProfile, { professionalId: this.id });
      this.profile.set(profile);
      const acts = (profile.acts ?? []).filter((a) => a.onlineBooking);
      if (acts.length === 1) {
        this.selectedActId.set(acts[0].id);
        void this.loadSlots();
      }
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.notFoundMessage.set(httpErrorDetail(err, this.transloco));
        this.notFound.set(true);
      } else {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected chooseAct(actId: string): void {
    this.selectedActId.set(actId === '' ? null : actId);
    this.clearChoice();
    this.windowFrom.set(todayKey());
    void this.loadSlots();
  }

  /** Déplace la fenêtre d'autant de jours qu'elle en affiche (7, ou 3 en données réduites), dans les bornes, puis la relit. */
  protected moveWindow(step: 1 | -1): void {
    if ((step < 0 && !this.canGoBack()) || (step > 0 && !this.canGoForward())) {
      return;
    }
    const target = addDays(this.windowFrom(), step * this.days());
    this.windowFrom.set(target < todayKey() ? todayKey() : target);
    this.clearChoice();
    void this.loadSlots();
  }

  protected async selectSlot(slot: Slot): Promise<void> {
    this.clearChoice();
    this.selectedSlot.set(slot);
    try {
      const conditions = await this.readConditions(slot.siteId as string);
      if (this.selectedSlot() === slot) {
        this.conditions.set(conditions);
      }
    } catch (err) {
      if (problemCode(err) === 'appointment.not_bookable') {
        this.unavailable.set(true);
      } else {
        this.conditionsError.set(httpErrorDetail(err, this.transloco));
      }
    }
  }

  protected signInNeeded(): boolean {
    return !this.auth.isLoggedIn();
  }

  /** Choix transmis au récapitulatif par l'adresse : il survit à la connexion. */
  protected bookingParams(slot: Slot): Record<string, string> {
    return { professionalId: this.id, siteId: slot.siteId as string, actId: this.selectedActId() as string, start: slot.start as string, slotId: slot.id as string };
  }

  /** Texte du créneau choisi : jour, heure d'Abidjan et lieu s'il figure sur la fiche. */
  protected selectedSlotText(slot: Slot): string {
    const lang = this.transloco.getActiveLang();
    const site = this.profile()?.practiceSites?.find((s) => s.id === slot.siteId)?.name;
    const when = `${abidjanDayLabel(abidjanDayKey(slot.start as string), lang)} ${abidjanTime(slot.start as string, lang)}`;
    return this.transloco.translate('directory.professional.selectedSlot', { when, site: site ?? '' });
  }

  private readConditions(siteId: string): Promise<BookingConditions> {
    return this.api.invoke(getBookingConditions, { professionalId: this.id, siteId, actId: this.selectedActId() as string });
  }

  /**
   * Aucun créneau : un établissement sans paiement sur place ou suspendu n'en a jamais (D5). La liste d'attente n'est proposée que
   * si un lieu de l'acte se réserve en ligne (ou si la vérification échoue pour une autre raison).
   */
  private async checkBookableSites(actId: string, request: number): Promise<void> {
    const establishmentId = this.profile()?.acts?.find((a) => a.id === actId)?.establishmentId;
    const sites = (this.profile()?.practiceSites ?? []).filter((s) => !establishmentId || !s.establishmentId || s.establishmentId === establishmentId);
    const bookable = await Promise.all(
      sites.map((site) =>
        this.readConditions(site.id).then(
          () => true,
          (err: unknown) => problemCode(err) !== 'appointment.not_bookable',
        ),
      ),
    );
    if (request === this.slotsRequest) {
      const none = sites.length > 0 && !bookable.includes(true);
      this.unavailable.set(none);
      this.noFreeSlot.set(!none);
    }
  }

  private clearChoice(): void {
    this.selectedSlot.set(null);
    this.conditions.set(null);
    this.conditionsError.set(null);
    this.unavailable.set(false);
    this.noFreeSlot.set(false);
  }

  /** Lit les créneaux libres de l'acte choisi sur la fenêtre courante, 7 jours (3 en données réduites) ; rien n'est demandé hors connexion. */
  protected async loadSlots(): Promise<void> {
    const actId = this.selectedActId();
    if (!actId || !this.id) {
      return;
    }
    this.slotsError.set(null);
    this.noFreeSlot.set(false);
    this.unavailable.set(false);
    if (!navigator.onLine) {
      this.online.set(false);
      this.slots.set([]);
      return;
    }
    this.online.set(true);
    const request = ++this.slotsRequest;
    this.loadedDays = this.days();
    // Une fenêtre passée (page ouverte la veille) revient à aujourd'hui.
    const from = this.windowFrom() < todayKey() ? todayKey() : this.windowFrom();
    this.windowFrom.set(from);
    this.slotsLoading.set(true);
    try {
      const slots = await this.api.invoke(listAvailableSlots, {
        professionalId: this.id,
        actId,
        from: dayStartIso(from),
        to: dayStartIso(addDays(from, this.days())),
      });
      if (request === this.slotsRequest) {
        this.slots.set(slots);
        if (slots.length === 0) {
          await this.checkBookableSites(actId, request);
        }
      }
    } catch (err) {
      if (request === this.slotsRequest) {
        this.slots.set([]);
        this.slotsError.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      if (request === this.slotsRequest) {
        this.slotsLoading.set(false);
      }
    }
  }
}
