import { AfterViewInit, ChangeDetectionStrategy, Component, computed, ElementRef, inject, input, linkedSignal, output, signal, untracked, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, Payment, refundPayment } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import { abidjanDateLong, abidjanTime, NoticeComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { ActionFeedback } from '../../core/action-feedback';
import { canRefund, formatXof, paymentSeverity, refundableXof, refundSeverity } from './payment-format';

/**
 * Vrai si l'issue de la demande est inconnue (réseau, erreur serveur, session expirée, débit limité, demande encore en cours) :
 * le nouvel essai garde sa clé d'idempotence.
 */
function unknownOutcome(err: unknown): boolean {
  const { status = 0, error } = err as { status?: number; error?: { code?: unknown } };
  return status === 0 || status === 401 || status === 429 || status >= 500 || error?.code === 'idempotency.in_progress';
}

/**
 * Détail d'un paiement de l'établissement et remboursement manuel (US-068, RG-072, D11) : total ou partiel, motif obligatoire sans
 * donnée de santé, une clé d'idempotence par tentative. Le remboursement n'annule pas le rendez-vous.
 */
@Component({
  selector: 'hy-payment-panel',
  imports: [MatButtonModule, TranslocoPipe, NoticeComponent, StatusBadgeComponent],
  template: `
    <section class="payment-panel" aria-labelledby="payment-panel-title">
      <div class="payment-panel__head">
        <h2 #title id="payment-panel-title" tabindex="-1">{{ 'payments.detail.title' | transloco: { code: payment().appointmentCode ?? '—' } }}</h2>
        <button mat-button type="button" class="payment-panel__refresh" (click)="changed.emit()">{{ 'payments.detail.refresh' | transloco }}</button>
        <button mat-button type="button" class="payment-panel__close" (click)="closed.emit()">{{ 'payments.detail.close' | transloco }}</button>
      </div>
      <p class="payment-panel__summary">
        <strong>{{ money(payment().amountXof) }}</strong>
        <app-ui-status-badge [label]="'ui.paymentStatus.' + payment().status | transloco" [severity]="severity(payment().status)" />
        <span>{{ 'ui.paymentChannel.' + payment().channel | transloco }}</span>
        @if (payment().payerPhoneMasked) {
          <span>{{ payment().payerPhoneMasked }}</span>
        }
        <span>{{ date(payment().createdAt) }}</span>
      </p>
      <p>{{ 'payments.refunded' | transloco: { amount: money(payment().refundedAmountXof) } }}</p>

      @if (payment().refunds.length > 0) {
        <h3>{{ 'payments.detail.refunds' | transloco }}</h3>
        <ul class="payment-panel__refunds">
          @for (refund of payment().refunds; track refund.id) {
            <li>
              <strong>{{ money(refund.amountXof) }}</strong>
              <app-ui-status-badge [label]="'ui.refundStatus.' + refund.status | transloco" [severity]="refundStatusSeverity(refund.status)" />
              <span>{{ 'ui.refundCause.' + refund.cause | transloco }}</span>
              <span>{{ date(refund.createdAt) }}</span>
              @if (refund.reason) {
                <span class="payment-panel__refund-reason">{{ 'payments.detail.reason' | transloco: { reason: refund.reason } }}</span>
              }
            </li>
          }
        </ul>
      }

      @if (error(); as message) {
        <app-ui-notice severity="danger" class="payment-panel__error">{{ message }}</app-ui-notice>
      }
      @if (unknown()) {
        <app-ui-notice severity="warning" class="payment-panel__verify">{{ 'payments.refund.unknownOutcome' | transloco }}</app-ui-notice>
      }
      @if (done()) {
        <app-ui-notice severity="success" class="payment-panel__success">{{ 'payments.refund.done' | transloco }}</app-ui-notice>
      }

      @if (refundable()) {
        <form class="payment-panel__form" novalidate (submit)="$event.preventDefault(); submit(amount.value, reason.value, reason)">
          <h3>{{ 'payments.refund.title' | transloco }}</h3>
          <p>{{ 'payments.refund.remaining' | transloco: { amount: money(remaining()) } }}</p>
          <label class="payment-panel__field">
            <span>{{ 'payments.refund.amount' | transloco }}</span>
            <input #amount class="payment-panel__amount" type="number" inputmode="numeric" min="1" step="1" required [value]="prefill()" />
          </label>
          <label class="payment-panel__field">
            <span>{{ 'payments.refund.reason' | transloco }}</span>
            <textarea #reason class="payment-panel__reason" rows="3" maxlength="500" required aria-describedby="payment-panel-hint"></textarea>
          </label>
          <p id="payment-panel-hint" class="payment-panel__hint">{{ 'payments.refund.reasonHint' | transloco }}</p>
          <button mat-flat-button type="submit" [disabled]="busy()">{{ 'payments.refund.submit' | transloco }}</button>
        </form>
      }
    </section>
  `,
  styles: `
    .payment-panel {
      display: grid;
      gap: var(--hy-space-8);
      margin-block-end: var(--hy-space-16);
      padding: var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-subtle);
      color: var(--hy-color-text-primary);
    }

    .payment-panel h2,
    .payment-panel h3,
    .payment-panel p {
      margin: 0;
    }

    .payment-panel h2 {
      font-size: 1.125rem;
      margin-inline-end: auto;
    }

    .payment-panel h3 {
      font-size: 1rem;
    }

    .payment-panel__head,
    .payment-panel__summary,
    .payment-panel__refunds li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8) var(--hy-space-12);
    }

    .payment-panel__refunds {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .payment-panel__refund-reason {
      inline-size: 100%;
      overflow-wrap: anywhere;
    }

    .payment-panel__form,
    .payment-panel__field {
      display: grid;
      gap: var(--hy-space-4);
    }

    .payment-panel__form {
      gap: var(--hy-space-8);
      max-inline-size: 32rem;
    }

    .payment-panel__amount,
    .payment-panel__reason {
      box-sizing: border-box;
      inline-size: 100%;
      min-block-size: var(--hy-density-touch-target);
      padding: var(--hy-space-8);
      border: 1px solid var(--hy-color-border-control);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
      font: inherit;
    }

    .payment-panel__amount:focus-visible,
    .payment-panel__reason:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .payment-panel__hint {
      color: var(--hy-color-text-secondary);
      font-size: 0.875rem;
    }

    .payment-panel__form button {
      justify-self: start;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentPanelComponent implements AfterViewInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly feedback = inject(ActionFeedback);
  private readonly active = inject(ActiveEstablishmentService);

  readonly payment = input.required<Payment>();
  readonly closed = output<void>();
  /** Le paiement est à relire. */
  readonly changed = output<void>();

  protected readonly severity = paymentSeverity;
  protected readonly refundStatusSeverity = refundSeverity;
  protected readonly remaining = computed(() => refundableXof(this.payment()));
  protected readonly refundable = computed(() => canRefund(this.payment()));
  /** Issue inconnue : la demande a peut-être été traitée. */
  protected readonly unknown = signal(false);
  /** Montant proposé à la saisie : il suit le reste remboursable, sauf après une issue inconnue, où la saisie est laissée telle quelle. */
  protected readonly prefill = linkedSignal<number, number>({
    source: this.remaining,
    computation: (remaining, previous) => (previous && untracked(this.unknown) ? previous.value : remaining),
  });
  protected readonly busy = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal<string | null>(null);
  private attempt: { signature: string; key: string } | null = null;
  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');

  /** Le panneau apparaît au-dessus de la liste : le focus y est porté (clavier, lecteur d'écran et défilement). */
  ngAfterViewInit(): void {
    this.title().nativeElement.focus();
  }

  protected money(amount: number): string {
    return formatXof(amount, this.transloco.getActiveLang());
  }

  protected date(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }

  protected async submit(amount: string, reason: string, field: HTMLTextAreaElement): Promise<void> {
    const amountXof = Number(amount);
    const trimmed = reason.trim();
    this.done.set(false);
    if (!Number.isInteger(amountXof) || amountXof < 1) {
      this.error.set(this.transloco.translate('payments.refund.amountRequired'));
      return;
    }
    if (!trimmed) {
      this.error.set(this.transloco.translate('payments.refund.reasonRequired'));
      return;
    }
    // Même demande après une issue inconnue : même clé ; toute autre demande : nouvelle clé.
    const signature = JSON.stringify([amountXof, trimmed]);
    if (this.attempt?.signature !== signature) {
      this.attempt = { signature, key: crypto.randomUUID() };
    }
    this.busy.set(true);
    this.error.set(null);
    this.unknown.set(false);
    try {
      await this.api.invoke(refundPayment, {
        paymentId: this.payment().id,
        'X-Establishment-Id': this.active.establishmentId() as string,
        'Idempotency-Key': this.attempt.key,
        body: { amountXof, reason: trimmed },
      });
      this.attempt = null;
      field.value = '';
      this.done.set(true);
      this.feedback.success('payments.refund.done');
      this.changed.emit();
    } catch (err) {
      const unknown = unknownOutcome(err);
      if (!unknown) {
        this.attempt = null;
      }
      const message = httpErrorDetail(err, this.transloco);
      this.error.set(message);
      this.feedback.error(message);
      if (unknown) {
        this.unknown.set(true);
        this.changed.emit();
      }
    } finally {
      this.busy.set(false);
    }
  }
}
