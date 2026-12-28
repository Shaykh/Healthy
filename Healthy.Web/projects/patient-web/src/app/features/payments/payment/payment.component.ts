import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Appointment, getAppointment, initiatePayment, listMyPayments, Payment, PaymentChannel, PaymentInput } from '@healthy/shared/api';
import { httpErrorDetail, problemCode } from '@healthy/shared/http';
import { NoticeComponent, PageHeaderComponent, XofPipe } from '@healthy/shared/ui';

import { ActionFeedback } from '../../../core/action-feedback';
import { Countdown } from '../../../core/countdown';
import { focusAfterRender } from '../../../core/focus';
import { isFinalRefusal } from '../../../core/intent-keys';
import { isCollected, isOpen } from '../../../core/payments';
import { TICKER } from '../../../core/ticker';

const CHANNELS: readonly PaymentChannel[] = ['orange', 'mtn', 'moov', 'wave', 'card'];
const PHONE = /^\+[1-9]\d{7,14}$/;
const POLL_MS = 5000;
/** Relectures automatiques au plus : au-delà (20 minutes), le bouton « Actualiser » reste. */
const MAX_POLLS = 240;
const NOT_READY_RETRIES = 5;
const NOT_READY_DELAY_MS = 2000;

/** État affiché, déduit du seul état rendu par le serveur (RG-061). */
type View = 'onSite' | 'success' | 'confirmed' | 'confirming' | 'waiting' | 'form' | 'deadline' | 'expired' | 'latePaid' | 'cancelled';

/**
 * Paiement en ligne d'un rendez-vous (US-060, D17), à une adresse propre au rendez-vous, donc retrouvable après fermeture :
 * montant, moyen de paiement (texte et pictogramme, sans logo), numéro payeur jamais conservé, compte à rebours calculé depuis la
 * durée restante rendue par le serveur, attente, échec avec nouvel essai et succès. La réussite n'est affichée que sur l'état lu au
 * serveur. La carte se saisit sur la page de l'agrégateur, jamais ici.
 */
@Component({
  selector: 'hy-payment',
  imports: [XofPipe, RouterLink, MatButtonModule, MatIconModule, TranslocoPipe, NoticeComponent, PageHeaderComponent],
  template: `
    <app-ui-page-header [title]="'payments.title' | transloco" [backLink]="'/rendez-vous/' + id" [backLabel]="'payments.back' | transloco" />

    @if (loading()) {
      <p class="payment__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else if (loadError(); as message) {
      <app-ui-notice severity="danger" class="payment__load-error">{{ message }}</app-ui-notice>
      <div class="actions"><button mat-stroked-button type="button" class="payment__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button></div>
    } @else if (appointment(); as a) {
      @if (a.paymentMode === 'online') {
        <p class="payment__amount">
          <strong>{{ (amountDue() ? 'payments.amount' : 'payments.amountPlain') | transloco: { amount: (a.onlineAmountXof | xof) } }}</strong>
          @if (a.onlineAmountKind) {
            <span class="hint">({{ 'payments.kind.' + a.onlineAmountKind | transloco }})</span>
          }
          <span class="hint">· {{ 'payments.code' | transloco: { code: a.code } }}</span>
        </p>
      }
      @if (a.status === 'pending_payment' && countdown.remaining() > 0) {
        <p class="payment__countdown">{{ 'appointments.online.holdRemaining' | transloco: { time: countdown.text() } }}</p>
      }

      <div class="payment__status" role="status" tabindex="-1">
        @switch (view()) {
          @case ('success') {
            <app-ui-notice severity="success">{{ 'payments.success' | transloco }}</app-ui-notice>
          }
          @case ('confirmed') {
            <app-ui-notice severity="success">{{ 'payments.confirmed' | transloco }}</app-ui-notice>
          }
          @case ('confirming') {
            <app-ui-notice severity="info">{{ 'payments.confirming' | transloco }}</app-ui-notice>
          }
          @case ('waiting') {
            @if (current(); as p) {
              <section class="panel">
                <h2>{{ 'payments.waitingTitle' | transloco }}</h2>
                <p>{{ 'ui.paymentChannel.' + p.channel | transloco }}</p>
                @if (p.channel === 'card') {
                  <p>{{ 'payments.waitingCard' | transloco }}</p>
                  @if (p.redirectUrl) {
                    <div class="actions">
                      <a mat-flat-button class="payment__redirect" [href]="p.redirectUrl" target="_blank" rel="noopener noreferrer">{{ 'payments.openCard' | transloco }}</a>
                    </div>
                  }
                } @else {
                  <p>{{ 'payments.waitingPhone' | transloco: { phone: p.payerPhoneMasked } }}</p>
                }
                <p class="hint">{{ 'payments.waitingNote' | transloco }}</p>
              </section>
            }
          }
          @case ('deadline') {
            <app-ui-notice severity="warning">{{ 'payments.deadline' | transloco }}</app-ui-notice>
          }
          @case ('expired') {
            <app-ui-notice severity="warning">{{ 'payments.expired' | transloco }}</app-ui-notice>
          }
          @case ('latePaid') {
            <app-ui-notice severity="warning">{{ 'payments.latePaid' | transloco }}</app-ui-notice>
          }
          @case ('cancelled') {
            <app-ui-notice severity="info">{{ 'payments.cancelled' | transloco }}</app-ui-notice>
          }
          @case ('onSite') {
            <app-ui-notice severity="info">{{ 'payments.onSite' | transloco }}</app-ui-notice>
          }
        }
      </div>

      @if (view() === 'form') {
        @if (current(); as last) {
          @if (last.status === 'failed') {
            <app-ui-notice severity="danger" class="payment__failed">
              {{ 'payments.failed' | transloco: { reason: ('ui.paymentFailure.' + (last.failureReason ?? 'provider_error') | transloco) } }}
              {{ 'payments.retryHint' | transloco }}
            </app-ui-notice>
          }
        }
        <form #form class="panel payment__form" novalidate (submit)="$event.preventDefault(); pay(form)">
          <fieldset class="payment__channels">
            <legend>{{ 'payments.channelLegend' | transloco }}</legend>
            @for (item of channels; track item) {
              <label class="payment__channel">
                <input type="radio" name="channel" [value]="item" [checked]="channel() === item" (change)="chooseChannel(item)" />
                <mat-icon aria-hidden="true">{{ item === 'card' ? 'credit_card' : 'smartphone' }}</mat-icon>
                <span>{{ 'ui.paymentChannel.' + item | transloco }}</span>
              </label>
            }
          </fieldset>
          @if (channel() === 'card') {
            <p class="hint">{{ 'payments.cardHint' | transloco }}</p>
          } @else {
            <label class="field">
              <span>{{ 'payments.phone' | transloco }}</span>
              <input class="payment__phone" type="tel" inputmode="tel" autocomplete="off" maxlength="24" aria-describedby="payment-phone-hint" />
            </label>
            <p id="payment-phone-hint" class="hint">{{ 'payments.phoneHint' | transloco }}</p>
          }
          @if (formError(); as message) {
            <app-ui-notice severity="danger" class="payment__error">{{ message }}</app-ui-notice>
          }
          @if (preparing()) {
            <p class="payment__preparing" role="status">{{ 'payments.preparing' | transloco }}</p>
          }
          <div class="actions">
            <button mat-flat-button type="submit" class="payment__submit" [disabled]="busy()">{{ 'payments.pay' | transloco: { amount: (a.onlineAmountXof | xof) } }}</button>
          </div>
        </form>
      } @else if (formError(); as message) {
        <app-ui-notice severity="danger" class="payment__error">{{ message }}</app-ui-notice>
      }

      @if (refunds().length > 0) {
        <ul class="payment__refunds">
          @for (refund of refunds(); track refund.id) {
            <li>
              {{ 'payments.refundLine' | transloco: { amount: (refund.amountXof | xof), status: ('ui.refundStatus.' + refund.status | transloco), cause: ('ui.refundCause.' + refund.cause | transloco) } }}
            </li>
          }
        </ul>
      }

      @if (stale()) {
        <app-ui-notice severity="warning" class="payment__stale">{{ 'payments.stale' | transloco }}</app-ui-notice>
      }
      <div class="actions">
        @if (stale() || view() === 'waiting' || view() === 'confirming' || view() === 'deadline' || view() === 'latePaid') {
          <button mat-stroked-button type="button" class="payment__refresh" (click)="refresh()">{{ 'payments.refresh' | transloco }}</button>
        }
        @if (view() === 'expired' && a.professionalId) {
          <a mat-stroked-button [routerLink]="['/directory/professionals', a.professionalId]">{{ 'payments.findSlot' | transloco }}</a>
        }
        <a mat-button class="payment__appointment" [routerLink]="['/rendez-vous', id]">{{ 'payments.seeAppointment' | transloco }}</a>
        <a mat-button routerLink="/paiements">{{ 'payments.mine' | transloco }}</a>
      </div>
    }
  `,
  styleUrl: '../../appointments/appointments.scss',
  styles: `
    .payment__amount {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
    }

    .payment__channels {
      margin: 0 0 var(--hy-space-12);
      padding: 0;
      border: 0;
    }

    .payment__channel {
      display: flex;
      align-items: center;
      gap: var(--hy-space-8);
      min-block-size: var(--hy-density-touch-target);
    }

    /* Libellé long sur petit écran : le bouton grandit au lieu de rogner le texte. */
    .payment__redirect {
      block-size: auto;
      min-block-size: var(--hy-density-touch-target);
      padding-block: var(--hy-space-8);
      text-align: center;
    }

    .payment__countdown {
      font-weight: var(--hy-font-weight-bold);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly ticker = inject(TICKER);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') as string;
  protected readonly channels = CHANNELS;

  protected readonly appointment = signal<Appointment | null>(null);
  protected readonly payments = signal<Payment[]>([]);
  protected readonly channel = signal<PaymentChannel | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly preparing = signal(false);
  protected readonly stale = signal(false);
  protected readonly countdown = new Countdown(this.ticker, () => void this.update());
  /** Dernière transaction du rendez-vous (la liste va du plus récent au plus ancien). */
  protected readonly current = computed(() => this.payments()[0]);
  protected readonly refunds = computed(() => this.payments().flatMap((payment) => payment.refunds));
  private readonly collected = computed(() => this.payments().find(isCollected));

  protected readonly view = computed<View>(() => {
    const a = this.appointment();
    const collected = this.collected();
    if (a?.paymentMode !== 'online') {
      return 'onSite';
    }
    switch (a.status) {
      case 'pending_payment':
        if (collected) {
          return 'confirming';
        }
        if (this.payments().some(isOpen)) {
          return 'waiting';
        }
        return this.countdown.remaining() > 0 ? 'form' : 'deadline';
      case 'expired':
        return collected?.status === 'succeeded' ? 'latePaid' : 'expired';
      case 'cancelled':
        return 'cancelled';
      default:
        return collected ? 'success' : 'confirmed';
    }
  });

  /** Le montant reste à payer ; ensuite (payé, annulé, expiré), il n'est plus annoncé « à payer ». */
  protected readonly amountDue = computed(() => this.appointment()?.status === 'pending_payment' && !this.collected());

  /** Clé d'idempotence de la tentative en cours, en mémoire seulement : son empreinte porte le numéro payeur (D13). */
  private attempt: { fingerprint: string; key: string } | null = null;
  private stopPolling: (() => void) | null = null;
  private polls = 0;
  private destroyed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.countdown.dispose();
      this.stopPolling?.();
    });
  }

  ngOnInit(): Promise<void> {
    return this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.loadError.set(null);
    try {
      await this.read();
    } catch (err) {
      this.loadError.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  protected async refresh(): Promise<void> {
    this.polls = 0;
    await this.update();
  }

  protected chooseChannel(channel: PaymentChannel): void {
    this.channel.set(channel);
    this.formError.set(null);
  }

  protected async pay(form: HTMLFormElement): Promise<void> {
    const input = form.querySelector<HTMLInputElement>('.payment__phone');
    const channel = this.channel();
    if (!channel) {
      this.formError.set(this.transloco.translate('payments.channelRequired'));
      return;
    }
    const body: PaymentInput = { appointmentId: this.id, channel };
    if (channel !== 'card') {
      const phone = (input as HTMLInputElement).value.replace(/[\s.-]/g, '');
      if (!PHONE.test(phone)) {
        this.formError.set(this.transloco.translate('payments.phoneInvalid'));
        return;
      }
      body.payerPhone = phone;
    }
    if (!navigator.onLine) {
      this.fail(this.transloco.translate('payments.offline'));
      return;
    }
    this.busy.set(true);
    this.formError.set(null);
    try {
      const payment = await this.initiate(body);
      if (!payment) {
        return;
      }
      this.payments.update((items) => [payment, ...items.filter((item) => item.id !== payment.id)]);
      if (payment.status === 'failed') {
        this.feedback.error(
          this.transloco.translate('payments.failed', { reason: this.transloco.translate(`ui.paymentFailure.${payment.failureReason ?? 'provider_error'}`) }),
        );
      }
      this.polls = 0;
      await this.update();
      focusAfterRender(this.injector, this.host, '.payment__status');
    } catch (err) {
      this.fail(httpErrorDetail(err, this.transloco));
      // Un conflit dit que l'état a changé : il est relu.
      if (problemCode(err)?.startsWith('payment.')) {
        await this.update();
      }
    } finally {
      this.busy.set(false);
      this.preparing.set(false);
    }
  }

  /**
   * Initie la tentative. La même clé sert tant que son issue est inconnue ; un refus définitif la renouvelle (le serveur conserve
   * la réponse d'une clé). Rendez-vous pas encore connu du paiement : nouvel essai borné. Rend `null` si l'écran a été quitté.
   */
  private async initiate(body: PaymentInput): Promise<Payment | null> {
    for (let retries = 0; ; retries++) {
      const fingerprint = JSON.stringify(body);
      if (this.attempt?.fingerprint !== fingerprint) {
        this.attempt = { fingerprint, key: crypto.randomUUID() };
      }
      try {
        const payment = await this.api.invoke(initiatePayment, { 'Idempotency-Key': this.attempt.key, body });
        this.attempt = null;
        return payment;
      } catch (err) {
        if (isFinalRefusal(err)) {
          this.attempt = null;
        }
        if (problemCode(err) !== 'payment.appointment_not_ready' || retries >= NOT_READY_RETRIES) {
          throw err;
        }
        this.preparing.set(true);
        await new Promise<void>((resolve) => this.ticker.later(NOT_READY_DELAY_MS, resolve));
        if (this.destroyed) {
          return null;
        }
      }
    }
  }

  private fail(message: string): void {
    this.formError.set(message);
    this.feedback.error(message);
  }

  /** Relecture silencieuse : un échec laisse le dernier état affiché, signalé comme peut-être périmé. */
  private async update(): Promise<void> {
    try {
      await this.read();
    } catch {
      this.stale.set(true);
      this.schedule();
    }
  }

  private async read(): Promise<void> {
    const [appointment, page] = await Promise.all([
      this.api.invoke(getAppointment, { appointmentId: this.id }),
      this.api.invoke(listMyPayments, { appointmentId: this.id }),
    ]);
    this.appointment.set(appointment);
    this.payments.set(page.items);
    this.stale.set(false);
    this.countdown.start(appointment.status === 'pending_payment' ? appointment.holdRemainingSeconds : undefined);
    this.schedule();
  }

  /** Relecture tant que le serveur peut encore changer l'état. */
  private schedule(): void {
    this.stopPolling?.();
    if (this.destroyed || !this.awaitsServer() || this.polls >= MAX_POLLS) {
      return;
    }
    this.stopPolling = this.ticker.later(POLL_MS, () => {
      this.polls++;
      void this.update();
    });
  }

  private awaitsServer(): boolean {
    const view = this.view();
    return view === 'waiting' || view === 'confirming' || view === 'deadline' || view === 'latePaid' || (view === 'expired' && this.payments().some(isOpen));
  }
}
