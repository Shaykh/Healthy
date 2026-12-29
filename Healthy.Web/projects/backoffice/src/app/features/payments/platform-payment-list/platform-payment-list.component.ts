import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { PaymentAlert, PaymentStatus, PlatformPayment } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  addDays,
  dayStartIso,
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NoticeComponent,
  PageHeaderComponent,
  StatusBadgeComponent,
} from '@healthy/shared/ui';

import { formatInstant, formatXof, paymentSeverity } from '../platform-payment-format';
import { PAGE_SIZE, PlatformPaymentFilters, PlatformPaymentsService } from '../platform-payments.service';

const ALERTS: readonly PaymentAlert[] = ['pending_too_long', 'refund_failed', 'success_not_applied', 'refund_pending_too_long'];
const STATUSES: readonly PaymentStatus[] = ['initiated', 'pending', 'succeeded', 'failed', 'refunded'];

/** Supervision des paiements de la plateforme : filtres par alerte et statut, sans aucun nom de patient (US-069, RG-070, D15). */
@Component({
  selector: 'app-platform-payment-list',
  imports: [
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslocoPipe,
    EmptyStateComponent,
    NoticeComponent,
    PageHeaderComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  templateUrl: './platform-payment-list.component.html',
  styleUrl: './platform-payment-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformPaymentListComponent {
  private readonly api = inject(PlatformPaymentsService);
  private readonly transloco = inject(TranslocoService);

  readonly alerts = ALERTS;
  readonly statuses = STATUSES;
  readonly severity = paymentSeverity;
  readonly payments = signal<PlatformPayment[] | null>(null);
  readonly names = signal<Record<string, string>>({});
  readonly total = signal(0);
  readonly page = signal(1);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZE)));
  private filters: PlatformPaymentFilters = {};

  constructor() {
    void this.load();
  }

  apply(alert: string, status: string, from: string, to: string): void {
    if (from && to && to < from) {
      this.error.set(this.transloco.translate('platformPayments.filters.invalidPeriod'));
      return;
    }
    this.filters = {
      ...(alert ? { alert: alert as PaymentAlert } : {}),
      ...(status ? { status: status as PaymentStatus } : {}),
      ...(from ? { from: dayStartIso(from) } : {}),
      // La borne de fin du contrat est exclue : le jour saisi est compris.
      ...(to ? { to: dayStartIso(addDays(to, 1)) } : {}),
    };
    this.page.set(1);
    void this.load();
  }

  go(step: 1 | -1): void {
    this.page.update((page) => page + step);
    void this.load();
  }

  money(amount: number): string {
    return formatXof(amount, this.transloco.getActiveLang());
  }

  date(iso: string): string {
    return formatInstant(iso, this.transloco.getActiveLang());
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const result = await this.api.list(this.page(), this.filters);
      this.payments.set(result.items);
      this.total.set(result.totalCount);
      this.names.set(await this.api.establishmentNames(result.items.map((p) => p.establishmentId)));
    } catch (err) {
      this.payments.set(null);
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }
}
