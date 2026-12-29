import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  Api,
  Appointment,
  cancelAppointment,
  getAppointment,
  getProfessionalPublicProfile,
  listAvailableSlots,
  listMyPayments,
  ProfessionalPublicProfile,
  rescheduleAppointment,
  RescheduleInput,
  Slot,
} from '@healthy/shared/api';
import { httpErrorDetail, problemCode, problemExtension } from '@healthy/shared/http';
import {
  abidjanDateLong,
  abidjanDayKey,
  abidjanTime,
  addDays,
  AppointmentCardComponent,
  dayStartIso,
  NoticeComponent,
  PageHeaderComponent,
  SlotPickerComponent,
  XofPipe,
} from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { downloadIcs, buildIcs } from '../../../core/calendar';
import { Countdown } from '../../../core/countdown';
import { focusAfterRender } from '../../../core/focus';
import { IntentKeys } from '../../../core/intent-keys';
import { TICKER } from '../../../core/ticker';
import { DIRECTORY_CONFIG } from '../../directory/directory-config';
import { shareUrl } from '../../directory/directory-links';
import { BookingRefusal, bookingRefusal, BookingRefusalComponent } from '../booking-refusal.component';

const WINDOW_DAYS = 7;
const MAX_BOOKING_HORIZON_DAYS = 180;
const todayKey = (): string => abidjanDayKey(new Date().toISOString());

/**
 * Détail d'un rendez-vous (US-034 à US-036, US-038) : carte, adresse, tarif, paiement et délai d'annulation ; annulation avec
 * avertissement du délai et motif libre facultatif (sans information médicale, V11), relu dans le détail seulement ; déplacement chez le même praticien, pour le
 * même acte, dans le même établissement (V3) ; calendrier sans motif ni acte (D14) ; lien de la fiche du praticien.
 */
@Component({
  selector: 'hy-appointment-detail',
  imports: [XofPipe, RouterLink, MatButtonModule, TranslocoPipe, AppointmentCardComponent, BookingRefusalComponent, NoticeComponent, PageHeaderComponent, SlotPickerComponent],
  template: `
    <app-ui-page-header [title]="'appointments.detail.title' | transloco" backLink="/rendez-vous" [backLabel]="'appointments.detail.back' | transloco" />

    @if (loading()) {
      <p class="detail__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else if (loadError(); as message) {
      <app-ui-notice severity="danger" class="detail__error">{{ message }}</app-ui-notice>
      <div class="actions"><button mat-stroked-button type="button" class="detail__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button></div>
    } @else if (appointment(); as a) {
      <app-ui-appointment-card
        [appointment]="a"
        [siteName]="place()"
        [practitionerLink]="a.professionalId ? ['/directory/professionals', a.professionalId] : undefined"
        [siteLink]="a.establishmentId ? ['/directory/establishments', a.establishmentId] : undefined"
      />
      @if (awaitingPayment()) {
        @if (countdown.remaining() > 0) {
          <p class="detail__countdown">{{ 'appointments.online.holdRemaining' | transloco: { time: countdown.text() } }}</p>
        }
        <div class="actions">
          <a mat-flat-button class="detail__pay" [routerLink]="['/rendez-vous', a.id, 'paiement']">{{ 'appointments.online.pay' | transloco }}</a>
        </div>
      }
      @if (a.status === 'expired') {
        <app-ui-notice severity="warning" class="detail__expired">{{ 'appointments.online.holdExpired' | transloco }}</app-ui-notice>
      }
      <dl class="panel">
        @if (address(); as text) {
          <dt>{{ 'appointments.detail.address' | transloco }}</dt>
          <dd class="detail__address">{{ text }}</dd>
        }
        @if (a.amountXof !== undefined) {
          <dt>{{ 'appointments.paymentTitle' | transloco }}</dt>
          <dd class="detail__fee">{{ 'appointments.fee' | transloco: { fee: (a.amountXof | xof) } }}</dd>
        }
        @if (a.paymentMode === 'online' && (a.status === 'pending_payment' || a.status === 'confirmed')) {
          <dt></dt>
          <dd class="detail__online">{{ onlineKey(a) | transloco: { amount: (a.onlineAmountXof | xof) } }}</dd>
        }
        @if (a.paymentMode === 'on_site') {
          <dt></dt>
          <dd class="detail__payment">{{ 'appointments.onSite' | transloco }}</dd>
        }
        @if (active() && a.cancellableFreeUntil) {
          <dt>{{ 'appointments.booking.cancellationTitle' | transloco }}</dt>
          <dd class="detail__conditions">{{ freeUntilText(a.cancellableFreeUntil) }}</dd>
        }
      </dl>
      @if (a.status === 'cancelled' && a.cancelledBy) {
        <p class="detail__cancelled-by">{{ 'appointments.detail.cancelledBy.' + a.cancelledBy | transloco }}</p>
      }
      @if (a.status === 'cancelled' && a.cancellationReason) {
        <dl class="panel detail__cancellation-reason">
          <dt>{{ 'appointments.detail.cancellationReason' | transloco }}</dt>
          <dd>{{ a.cancellationReason }}</dd>
        </dl>
      }

      <div class="actions">
        @if (active()) {
          <button mat-stroked-button type="button" class="detail__move" [attr.aria-expanded]="panel() === 'move'" (click)="openMove()">{{ 'appointments.detail.move' | transloco }}</button>
        }
        @if (active() || awaitingPayment()) {
          <button mat-stroked-button type="button" class="detail__cancel" [attr.aria-expanded]="panel() === 'cancel'" (click)="openPanel('cancel')">{{ 'appointments.detail.cancel' | transloco }}</button>
        }
        @if (active()) {
          <button mat-button type="button" class="detail__calendar" (click)="addToCalendar(a)">{{ 'appointments.detail.calendar' | transloco }}</button>
        }
        @if (a.paymentMode === 'online' && a.status !== 'pending_payment') {
          <a mat-button class="detail__see-payment" [routerLink]="['/rendez-vous', a.id, 'paiement']">{{ 'appointments.online.seePayment' | transloco }}</a>
        }
        @if (a.professionalId) {
          <button mat-button type="button" class="detail__share" (click)="share(a.professionalId)">{{ 'appointments.detail.share' | transloco }}</button>
        }
      </div>

      @if (actionError(); as message) {
        <app-ui-notice severity="danger" class="detail__action-error">{{ message }}</app-ui-notice>
      }

      @if (panel() === 'cancel') {
        <section class="panel detail__cancel-panel">
          <h2 tabindex="-1">{{ 'appointments.detail.cancelTitle' | transloco }}</h2>
          @if (a.paymentMode === 'online') {
            @let fate = cancelFate(a);
            <app-ui-notice severity="warning" class="detail__fate">{{ fate.key | transloco: { amount: (fate.amountXof | xof) } }}</app-ui-notice>
          } @else if (late()) {
            <app-ui-notice severity="warning" class="detail__late-warning">{{ 'appointments.detail.lateWarning' | transloco }}</app-ui-notice>
          }
          <label class="field">
            <span>{{ 'appointments.detail.reason' | transloco }}</span>
            <textarea #reason class="detail__reason" maxlength="500" rows="3" aria-describedby="detail-reason-hint"></textarea>
          </label>
          <p id="detail-reason-hint" class="hint">{{ 'appointments.detail.reasonHint' | transloco }}</p>
          <div class="actions">
            <button mat-flat-button type="button" class="detail__confirm-cancel" [disabled]="busy()" (click)="cancel(reason.value)">{{ 'appointments.detail.confirmCancel' | transloco }}</button>
            <button mat-button type="button" class="detail__close-panel" (click)="openPanel(null)">{{ 'appointments.detail.keep' | transloco }}</button>
          </div>
        </section>
      }

      @if (panel() === 'move') {
        <section class="panel detail__move-panel">
          <h2 tabindex="-1">{{ 'appointments.detail.moveTitle' | transloco }}</h2>
          <p class="hint">{{ 'appointments.detail.moveHint' | transloco }}</p>
          @if (a.paymentMode === 'online') {
            <p class="hint">{{ 'appointments.online.moveDeferred' | transloco }}</p>
            @if (late()) {
              <app-ui-notice severity="warning" class="detail__fate">
                {{ (a.onlineAmountKind === 'deposit' ? 'appointments.online.lateMoveDeposit' : 'appointments.online.lateMoveFull') | transloco: { amount: (a.onlineAmountXof | xof) } }}
              </app-ui-notice>
            }
          } @else if (late()) {
            <app-ui-notice severity="warning" class="detail__late-warning">{{ 'appointments.detail.lateWarning' | transloco }}</app-ui-notice>
          }
          @if (slotsError(); as message) {
            <app-ui-notice severity="danger" class="detail__slots-error">
              {{ message }}
              <button mat-button type="button" class="detail__slots-retry" (click)="loadSlots()">{{ 'directory.common.retry' | transloco }}</button>
            </app-ui-notice>
          } @else {
            <app-ui-slot-picker [slots]="slots()" [from]="windowFrom()" [loading]="slotsLoading()" [canGoBack]="canGoBack()" [canGoForward]="canGoForward()"
              (slotSelected)="chooseSlot($event)" (previousWindow)="moveWindow(-1)" (nextWindow)="moveWindow(1)"
            />
          }
          @if (taken()) {
            <!-- Entre le sélecteur et le bouton : en haut du panneau, le message restait hors de l'écran (ANO-16-009). -->
            <app-ui-notice severity="warning" [role]="'alert'">
              <div class="detail__taken" tabindex="-1">
                <p><strong>{{ 'errors.appointment.slot_unavailable' | transloco }}</strong> {{ 'appointments.detail.unchanged' | transloco }}</p>
                @if (alternatives().length > 0) {
                  <p>{{ 'appointments.booking.alternatives' | transloco }}</p>
                  <div class="actions">
                    @for (alternative of alternatives(); track alternative.id) {
                      <button mat-stroked-button type="button" class="detail__alternative" (click)="chooseSlot(alternative)">{{ dateTime(alternative.start!) }}</button>
                    }
                  </div>
                }
              </div>
            </app-ui-notice>
          }
          @if (newSlot(); as slot) {
            <p class="detail__new-slot" role="status">{{ 'appointments.detail.newSlot' | transloco: { when: dateTime(slot.start!) } }}</p>
          }
          @if (refusal(); as r) {
            <hy-booking-refusal class="refusal" [refusal]="r" />
          }
          <div class="actions">
            <button mat-flat-button type="button" class="detail__confirm-move" [disabled]="busy() || !newSlot()" (click)="move(a)">{{ 'appointments.detail.confirmMove' | transloco }}</button>
            <button mat-button type="button" class="detail__close-panel" (click)="openPanel(null)">{{ 'appointments.detail.keep' | transloco }}</button>
          </div>
        </section>
      }
    }
  `,
  styleUrl: '../appointments.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppointmentDetailComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly intents = inject(IntentKeys);
  private readonly config = inject(DIRECTORY_CONFIG);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  private readonly id = this.route.snapshot.paramMap.get('id') as string;
  protected readonly appointment = signal<Appointment | null>(null);
  private readonly profile = signal<ProfessionalPublicProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly refusal = signal<BookingRefusal | null>(null);
  protected readonly panel = signal<'cancel' | 'move' | null>(null);
  /** Paiement encaissé du rendez-vous : montant et reste à rembourser ; indéfini tant qu'il n'est pas lu. */
  private readonly collected = signal<{ amountXof: number; restXof: number } | undefined>(undefined);

  protected readonly windowFrom = signal(todayKey());
  protected readonly slots = signal<Slot[]>([]);
  protected readonly slotsLoading = signal(false);
  protected readonly slotsError = signal<string | null>(null);
  protected readonly newSlot = signal<Slot | null>(null);
  protected readonly taken = signal(false);
  protected readonly alternatives = signal<Slot[]>([]);

  /** En attente de paiement et pas encore commencé : il se paie ou s'annule, mais ne se déplace pas (D4). */
  protected readonly awaitingPayment = computed(() => {
    const a = this.appointment();
    return a?.status === 'pending_payment' && Date.parse(a.start as string) > Date.now();
  });
  protected readonly countdown = new Countdown(inject(TICKER), () => void this.reread());
  /** Annulation et déplacement : rendez-vous confirmé et pas encore commencé (RG-041). */
  protected readonly active = computed(() => {
    const a = this.appointment();
    return a?.status === 'confirmed' && Date.parse(a.start as string) > Date.now();
  });
  protected readonly late = computed(() => {
    const limit = this.appointment()?.cancellableFreeUntil;
    return !!limit && Date.parse(limit) < Date.now();
  });
  /** Adresse publiée du lieu, lue sur la fiche du praticien. */
  /** Lieu et établissement publiés par la fiche ; sans fiche, le nom du site porté par le rendez-vous. */
  protected readonly place = computed(() => {
    const a = this.appointment();
    const site = this.profile()?.practiceSites?.find((s) => s.id === a?.siteId);
    return [site?.establishmentName, a?.siteName].filter((part) => !!part).join(', ') || undefined;
  });
  protected readonly address = computed(() => {
    const site = this.profile()?.practiceSites?.find((s) => s.id === this.appointment()?.siteId);
    return [site?.addressLine, site?.landmark].filter((part) => !!part).join(', ');
  });
  protected readonly canGoBack = computed(() => this.windowFrom() > todayKey());
  protected readonly canGoForward = computed(() => addDays(this.windowFrom(), WINDOW_DAYS) < addDays(todayKey(), MAX_BOOKING_HORIZON_DAYS));

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.countdown.dispose();
      this.intents.settle(`reschedule.${this.id}`);
    });
  }

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.loadError.set(null);
    try {
      const appointment = await this.api.invoke(getAppointment, { appointmentId: this.id });
      this.show(appointment);
      await this.loadProfile(appointment.professionalId);
    } catch (err) {
      this.loadError.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  private show(appointment: Appointment): void {
    this.appointment.set(appointment);
    this.countdown.start(appointment.status === 'pending_payment' ? appointment.holdRemainingSeconds : undefined);
  }

  /** Retenue échue : l'état est relu au serveur, lui seul fait foi. */
  private async reread(): Promise<void> {
    try {
      this.show(await this.api.invoke(getAppointment, { appointmentId: this.id }));
    } catch {
      // L'état affiché reste ; il sera relu à la prochaine ouverture.
    }
  }

  /** Montant en ligne : à payer tant que le paiement est attendu, sinon acompte ou tarif entier. */
  protected onlineKey(a: Appointment): string {
    if (a.status === 'pending_payment') {
      return 'appointments.online.toPay';
    }
    return a.onlineAmountKind === 'deposit' ? 'appointments.online.paidDeposit' : 'appointments.online.paidFull';
  }

  /**
   * Sort exact du montant payé en ligne si le patient annule maintenant (D10). Un remboursement déjà fait ou en cours est déduit ;
   * sans le paiement, aucun montant n'est annoncé.
   */
  protected cancelFate(a: Appointment): { key: string; amountXof?: number } {
    if (a.status === 'pending_payment') {
      return { key: 'appointments.online.cancelPending' };
    }
    const retained = this.late() && a.onlineAmountKind === 'deposit';
    const paid = this.collected();
    if (!paid) {
      return { key: retained ? 'appointments.online.cancelRetainedUnknown' : 'appointments.online.cancelRefundUnknown' };
    }
    if (paid.restXof === 0) {
      return { key: 'appointments.online.cancelNothingLeft' };
    }
    if (paid.restXof < paid.amountXof) {
      return { key: retained ? 'appointments.online.cancelRetainedRemaining' : 'appointments.online.cancelRemaining', amountXof: paid.restXof };
    }
    const full = this.late() ? 'appointments.online.cancelFullLate' : 'appointments.online.cancelRefund';
    return { key: retained ? 'appointments.online.cancelRetained' : full, amountXof: a.onlineAmountXof };
  }

  /** Lecture au mieux à l'ouverture du panneau : le serveur reste seul juge du montant remboursé. */
  private async readCollected(): Promise<void> {
    this.collected.set(undefined);
    const a = this.appointment();
    if (a?.paymentMode !== 'online' || a.status !== 'confirmed') {
      return;
    }
    try {
      const { items } = await this.api.invoke(listMyPayments, { appointmentId: this.id });
      const payment = items.find((p) => p.status === 'succeeded' || p.status === 'refunded');
      if (payment) {
        const reserved = payment.refunds.filter((r) => r.status !== 'failed').reduce((sum, r) => sum + r.amountXof, 0);
        this.collected.set({ amountXof: payment.amountXof, restXof: Math.max(0, payment.amountXof - reserved) });
      }
    } catch {
      // La formule sans montant reste affichée.
    }
  }

  protected freeUntilText(limit: string): string {
    const lang = this.transloco.getActiveLang();
    return this.transloco.translate('appointments.detail.freeUntil', { date: abidjanDateLong(limit, lang), time: abidjanTime(limit, lang) });
  }

  protected dateTime(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }

  protected openPanel(panel: 'cancel' | 'move' | null): void {
    this.panel.set(panel);
    this.actionError.set(null);
    this.refusal.set(null);
    this.taken.set(false);
    this.newSlot.set(null);
    if (panel === 'cancel') {
      void this.readCollected();
    }
    // Le panneau s'ouvre sous les boutons : sur un téléphone, il est amené en haut de l'écran et son titre prend le focus.
    if (panel) {
      afterNextRender(
        () => {
          const section = this.host.querySelector(`.detail__${panel}-panel`) as HTMLElement;
          (section.querySelector('h2') as HTMLElement).focus({ preventScroll: true });
          section.scrollIntoView?.({ block: 'start' });
        },
        { injector: this.injector },
      );
    }
  }

  protected async openMove(): Promise<void> {
    this.openPanel('move');
    this.windowFrom.set(todayKey());
    await this.loadSlots();
  }

  protected async moveWindow(step: 1 | -1): Promise<void> {
    this.windowFrom.set(addDays(this.windowFrom(), step * WINDOW_DAYS));
    this.newSlot.set(null);
    await this.loadSlots();
  }

  protected chooseSlot(slot: Slot): void {
    this.newSlot.set(slot);
  }

  protected async loadSlots(): Promise<void> {
    const { professionalId, actId } = this.appointment() as Appointment;
    const from = this.windowFrom();
    this.slotsLoading.set(true);
    this.slotsError.set(null);
    try {
      this.slots.set(
        await this.api.invoke(listAvailableSlots, {
          professionalId: professionalId as string,
          actId: actId as string,
          from: dayStartIso(from),
          to: dayStartIso(addDays(from, WINDOW_DAYS)),
        }),
      );
    } catch (err) {
      this.slots.set([]);
      this.slotsError.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.slotsLoading.set(false);
    }
  }

  protected async cancel(reason: string): Promise<void> {
    const text = reason.trim();
    this.busy.set(true);
    this.actionError.set(null);
    try {
      const cancelled = await this.api.invoke(cancelAppointment, { appointmentId: this.id, body: text ? { reason: text } : {} });
      this.show(cancelled);
      this.openPanel(null);
      this.feedback.success('appointments.detail.cancelled');
      if (text) {
        await this.readCancellationReason(cancelled);
      }
    } catch (err) {
      this.fail(err);
    } finally {
      this.busy.set(false);
    }
  }

  /** La réponse d'une annulation ne porte pas le motif : seul le détail le rend. Lecture au mieux, l'annulation est déjà acquise. */
  private async readCancellationReason(cancelled: Appointment): Promise<void> {
    try {
      const { cancellationReason } = await this.api.invoke(getAppointment, { appointmentId: this.id });
      this.appointment.set({ ...cancelled, cancellationReason });
    } catch {
      // Le motif paraîtra à la prochaine ouverture.
    }
  }

  protected async move(appointment: Appointment): Promise<void> {
    const slot = this.newSlot() as Slot;
    const body: RescheduleInput = {
      newSlot: {
        professionalId: appointment.professionalId as string,
        siteId: slot.siteId as string,
        actId: appointment.actId as string,
        start: slot.start as string,
        slotId: slot.id as string,
      },
    };
    const scope = `reschedule.${this.id}`;
    this.busy.set(true);
    this.actionError.set(null);
    this.refusal.set(null);
    this.taken.set(false);
    try {
      this.appointment.set(
        await this.api.invoke(rescheduleAppointment, { appointmentId: this.id, 'Idempotency-Key': this.intents.keyFor(scope, body), body }),
      );
      this.intents.settle(scope);
      this.openPanel(null);
      this.feedback.success('appointments.detail.moved');
    } catch (err) {
      this.intents.settle(scope, err);
      // Le déplacement ne porte que sur le consentement de l'appelant : aucune personne à désigner.
      const refusal = bookingRefusal(err, undefined, []);
      if (refusal) {
        this.refusal.set(refusal);
      } else if (problemCode(err) === 'appointment.slot_unavailable') {
        this.alternatives.set(problemExtension<Slot>(err, 'alternatives'));
        this.newSlot.set(null);
        this.taken.set(true);
        await this.loadSlots();
        // Après la relecture des créneaux : la page a alors sa hauteur définitive. Panneau fermé entre-temps : plus rien à montrer.
        if (this.taken()) {
          focusAfterRender(this.injector, this.host, '.detail__taken');
        }
      } else {
        this.fail(err);
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected addToCalendar(a: Appointment): void {
    const ics = buildIcs(
      {
        uid: `${a.id}@seneya`,
        start: a.start as string,
        end: a.end as string,
        title: this.transloco.translate('appointments.calendar.title'),
        description: a.professionalDisplayName,
        location: [a.siteName, this.address()].filter((part) => !!part).join(', '),
      },
      new Date(),
    );
    downloadIcs(`rendez-vous-${a.code}.ics`, ics);
  }

  protected async share(professionalId: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(shareUrl(this.config.publicBaseUrl, 'professional', professionalId));
      this.feedback.success('directory.common.linkCopied');
    } catch {
      this.feedback.error(this.transloco.translate('directory.common.copyFailed'));
    }
  }

  private fail(err: unknown): void {
    const message = httpErrorDetail(err, this.transloco);
    this.actionError.set(message);
    this.feedback.error(message);
  }

  /** Lecture au mieux : sans la fiche, seule l'adresse manque. */
  private async loadProfile(professionalId: string | undefined): Promise<void> {
    if (!professionalId) {
      return;
    }
    try {
      this.profile.set(await this.api.invoke(getProfessionalPublicProfile, { professionalId }));
    } catch {
      this.profile.set(null);
    }
  }
}
