import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, getPayment, listEstablishmentPayments, Payment, PaymentStatus } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  abidjanDateLong,
  abidjanTime,
  addDays,
  dayStartIso,
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NoticeComponent,
  PageHeaderComponent,
  StatusBadgeComponent,
} from '@healthy/shared/ui';

import { focusAfterRender } from '../../core/focus';
import { formatXof, paymentSeverity } from './payment-format';
import { PaymentPanelComponent } from './payment-panel.component';

const PAGE_SIZE = 20;
const STATUSES: readonly PaymentStatus[] = ['initiated', 'pending', 'succeeded', 'failed', 'refunded'];

interface Filters {
  status?: PaymentStatus;
  appointmentCode?: string;
  from?: string;
  to?: string;
}

/**
 * « Paiements » de l'établissement actif (US-068, POL-162) : liste filtrable et paginée, détail et remboursement. Aucun nom de
 * patient ni numéro complet : le code du rendez-vous et le numéro masqué seulement (D13).
 */
@Component({
  selector: 'hy-payments',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    NoticeComponent,
    PageHeaderComponent,
    StatusBadgeComponent,
    PaymentPanelComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  template: `
    <section class="payments">
      <app-ui-page-header [title]="'payments.title' | transloco" [intro]="'payments.intro' | transloco" />

      <form class="payments__filters" novalidate (submit)="$event.preventDefault(); apply(status.value, code.value, from.value, to.value)">
        <mat-form-field floatLabel="always">
          <mat-label>{{ 'payments.filters.status' | transloco }}</mat-label>
          <select matNativeControl #status class="payments__status">
            <option value="">{{ 'payments.filters.allStatuses' | transloco }}</option>
            @for (s of statuses; track s) {
              <option [value]="s">{{ 'ui.paymentStatus.' + s | transloco }}</option>
            }
          </select>
        </mat-form-field>
        <mat-form-field floatLabel="always">
          <mat-label>{{ 'payments.filters.code' | transloco }}</mat-label>
          <input matInput #code class="payments__code" autocomplete="off" />
        </mat-form-field>
        <mat-form-field floatLabel="always">
          <mat-label>{{ 'payments.filters.from' | transloco }}</mat-label>
          <input matInput #from type="date" class="payments__from" />
        </mat-form-field>
        <mat-form-field floatLabel="always">
          <mat-label>{{ 'payments.filters.to' | transloco }}</mat-label>
          <input matInput #to type="date" class="payments__to" />
        </mat-form-field>
        <button mat-flat-button type="submit" [disabled]="loading()">{{ 'payments.filters.apply' | transloco }}</button>
      </form>

      @if (error(); as message) {
        <app-ui-notice severity="danger" class="payments__error">{{ message }}</app-ui-notice>
      }
      @if (detailError(); as message) {
        <app-ui-notice severity="danger" class="payments__error">{{ message }}</app-ui-notice>
      }
      @if (loading()) {
        <p class="payments__loading" role="status">{{ 'payments.loading' | transloco }}</p>
      }

      <!-- Paiement ouvert sorti de la liste relue (remboursé alors que la liste est filtrée) : son détail reste affiché. -->
      @for (item of detached(); track item.id) {
        <hy-payment-panel class="payments__detached" [payment]="item" (closed)="close()" (changed)="refresh(item.id)" />
      }

      @if (payments(); as list) {
        @if (list.length === 0) {
          <app-ui-empty-state icon="payments" [message]="'payments.empty' | transloco" />
        } @else {
          <ul class="payments__list">
            @for (payment of list; track payment.id) {
              <li class="payments__item" [class.payments__item--open]="isOpen(payment.id)">
                <div class="payments__main">
                  <span class="payments__amount">{{ money(payment.amountXof) }}</span>
                  <app-ui-status-badge [label]="'ui.paymentStatus.' + payment.status | transloco" [severity]="severity(payment.status)" />
                </div>
                <div class="payments__facts">
                  <span>{{ date(payment.createdAt) }}</span>
                  <span>{{ 'payments.appointmentCode' | transloco: { code: payment.appointmentCode ?? '—' } }}</span>
                  <span>{{ 'ui.paymentChannel.' + payment.channel | transloco }}</span>
                  @if (payment.payerPhoneMasked) {
                    <span>{{ payment.payerPhoneMasked }}</span>
                  }
                  @if (payment.refundedAmountXof > 0) {
                    <span>{{ 'payments.refunded' | transloco: { amount: money(payment.refundedAmountXof) } }}</span>
                  }
                </div>
                <button mat-stroked-button type="button" class="payments__open" [id]="'payment-open-' + payment.id" [attr.aria-expanded]="isOpen(payment.id)"
                  [attr.aria-label]="'payments.openLabel' | transloco: { code: payment.appointmentCode ?? '', amount: money(payment.amountXof) }"
                  (click)="toggle(payment.id)">
                  {{ 'payments.open' | transloco }}
                </button>
                @for (item of selected(); track item.id) {
                  @if (item.id === payment.id) {
                    <hy-payment-panel class="payments__detail" [payment]="item" (closed)="close(item.id)" (changed)="refresh(item.id)" />
                  }
                }
              </li>
            }
          </ul>
          @if (pages() > 1) {
            <nav class="payments__pages" [attr.aria-label]="'payments.pages.label' | transloco">
              <button mat-button type="button" class="payments__previous" [disabled]="page() === 1 || loading()" (click)="go(-1)">{{ 'payments.pages.previous' | transloco }}</button>
              <span>{{ 'payments.pages.position' | transloco: { page: page(), pages: pages() } }}</span>
              <button mat-button type="button" class="payments__next" [disabled]="page() >= pages() || loading()" (click)="go(1)">{{ 'payments.pages.next' | transloco }}</button>
            </nav>
          }
        }
      }
    </section>
  `,
  styles: `
    .payments {
      display: block;
      max-inline-size: 64rem;
      margin: 0 auto;
    }

    .payments__filters {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8);
      margin-block-end: var(--hy-space-16);
    }

    .payments__filters mat-form-field {
      flex: 1 1 11rem;
    }

    .payments__list {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .payments__item {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8) var(--hy-space-16);
      padding: var(--hy-space-12);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
    }

    /* Paiement ouvert : son détail est dans le même cadre, sous sa ligne (ANO-17-007). */
    .payments__item--open {
      border-color: var(--hy-color-primary-default);
    }

    .payments__detached {
      display: block;
      margin-block-end: var(--hy-space-16);
    }

    .payments__detail {
      flex: 1 0 100%;
      min-inline-size: 0;
    }

    .payments__main,
    .payments__facts,
    .payments__pages {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-8) var(--hy-space-12);
    }

    .payments__facts {
      color: var(--hy-color-text-secondary);
      font-size: 0.875rem;
    }

    .payments__amount {
      font-weight: var(--hy-font-weight-bold);
      font-variant-numeric: tabular-nums;
    }

    .payments__open {
      margin-inline-start: auto;
    }

    .payments__pages {
      justify-content: center;
      margin-block-start: var(--hy-space-12);
    }

    .payments__loading {
      color: var(--hy-color-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentsComponent {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly active = inject(ActiveEstablishmentService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  protected readonly statuses = STATUSES;
  protected readonly severity = paymentSeverity;
  protected readonly payments = signal<Payment[] | null>(null);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Échec de la lecture d'un paiement : distinct de celui de la liste, qu'une relecture de la liste n'efface pas. */
  protected readonly detailError = signal<string | null>(null);
  /** Paiement ouvert (liste d'un élément au plus) : un autre paiement ouvert recrée le panneau. */
  protected readonly selected = signal<Payment[]>([]);
  /** Paiement ouvert absent de la liste affichée. */
  protected readonly detached = computed(() => this.selected().filter((item) => !this.payments()?.some((p) => p.id === item.id)));
  private readonly filters = signal<Filters>({});
  private readonly version = signal(0);
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZE)));

  constructor() {
    effect(() => {
      this.active.establishmentId();
      untracked(() => {
        this.selected.set([]);
        this.page.set(1);
      });
    });
    effect(() => {
      const request = { establishmentId: this.active.establishmentId(), filters: this.filters(), page: this.page(), version: this.version() };
      untracked(() => void this.load(request.establishmentId, request.filters, request.page));
    });
  }

  protected apply(status: string, code: string, from: string, to: string): void {
    if (from && to && to < from) {
      this.error.set(this.transloco.translate('payments.filters.invalidPeriod'));
      return;
    }
    const appointmentCode = code.trim();
    this.selected.set([]);
    this.page.set(1);
    this.filters.set({
      ...(status ? { status: status as PaymentStatus } : {}),
      ...(appointmentCode ? { appointmentCode } : {}),
      ...(from ? { from: dayStartIso(from) } : {}),
      // La borne de fin du contrat est exclue : le jour saisi est compris.
      ...(to ? { to: dayStartIso(addDays(to, 1)) } : {}),
    });
  }

  protected go(step: 1 | -1): void {
    this.selected.set([]);
    this.page.update((page) => page + step);
  }

  protected isOpen(paymentId: string): boolean {
    return this.selected().some((item) => item.id === paymentId);
  }

  protected async toggle(paymentId: string): Promise<void> {
    if (this.isOpen(paymentId)) {
      this.selected.set([]);
      return;
    }
    await this.open(paymentId);
  }

  /** Ferme le détail ; le focus revient au bouton de la ligne, quand elle est affichée. */
  protected close(paymentId?: string): void {
    this.selected.set([]);
    if (paymentId) {
      focusAfterRender(this.injector, this.host, `#payment-open-${paymentId}`);
    }
  }

  private async open(paymentId: string): Promise<void> {
    this.detailError.set(null);
    this.selected.set([]);
    try {
      this.selected.set([await this.api.invoke(getPayment, { paymentId })]);
    } catch (err) {
      this.detailError.set(httpErrorDetail(err, this.transloco));
    }
  }

  /** Relit la liste et le paiement ouvert, après une action ou à la demande. */
  protected async refresh(paymentId: string): Promise<void> {
    this.version.update((v) => v + 1);
    this.detailError.set(null);
    try {
      const payment = await this.api.invoke(getPayment, { paymentId });
      this.selected.update((current) => (current.some((p) => p.id === paymentId) ? [payment] : current));
    } catch (err) {
      this.detailError.set(httpErrorDetail(err, this.transloco));
    }
  }

  protected money(amount: number): string {
    return formatXof(amount, this.transloco.getActiveLang());
  }

  protected date(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }

  private async load(establishmentId: string | null, filters: Filters, page: number): Promise<void> {
    if (!establishmentId) {
      this.payments.set(null);
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    try {
      const result = await this.api.invoke(listEstablishmentPayments, { 'X-Establishment-Id': establishmentId, page, pageSize: PAGE_SIZE, ...filters });
      this.payments.set(result.items);
      this.total.set(result.totalCount);
    } catch (err) {
      this.payments.set(null);
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }
}
