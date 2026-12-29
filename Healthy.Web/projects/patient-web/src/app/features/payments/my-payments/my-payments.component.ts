import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, listMyPayments, Payment } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { abidjanDateLong, abidjanTime, EmptyStateComponent, NoticeComponent, PageHeaderComponent, StatusBadgeComponent, XofPipe } from '@healthy/shared/ui';

import { BookingPeople } from '../../../core/booking-people';
import { paymentSeverity } from '../../../core/payments';

const PAGE_SIZE = 20;

/**
 * « Mes paiements » (US-063, hors reçu) : paiements en ligne du patient et de ses proches, du plus récent au plus ancien, avec
 * statut, numéro payeur masqué et remboursements. Aucun motif de remboursement n'est rendu au patient.
 */
@Component({
  selector: 'hy-my-payments',
  imports: [XofPipe, RouterLink, MatButtonModule, TranslocoPipe, EmptyStateComponent, NoticeComponent, PageHeaderComponent, StatusBadgeComponent],
  template: `
    <app-ui-page-header [title]="'payments.mine' | transloco" [intro]="'payments.mineIntro' | transloco" />

    @if (error(); as message) {
      <app-ui-notice severity="danger" class="payments__error">{{ message }}</app-ui-notice>
      <div class="actions"><button mat-stroked-button type="button" class="payments__retry" (click)="load(1)">{{ 'directory.common.retry' | transloco }}</button></div>
    }
    @if (loading()) {
      <p class="payments__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
    } @else {
      <ul class="payments">
        @for (payment of items(); track payment.id) {
          <li class="panel payments__item">
            <p>
              <strong>{{ 'payments.value' | transloco: { amount: (payment.amountXof | xof) } }}</strong>
              <app-ui-status-badge [label]="'ui.paymentStatus.' + payment.status | transloco" [severity]="severity(payment.status)" />
            </p>
            <p>{{ dateTime(payment.createdAt) }} · {{ 'ui.paymentChannel.' + payment.channel | transloco }}</p>
            @if (people.label(payment.patientId); as person) {
              <p>{{ 'ui.appointmentCard.person' | transloco: { name: person } }}</p>
            }
            @if (payment.appointmentCode) {
              <p class="hint">{{ 'payments.code' | transloco: { code: payment.appointmentCode } }}</p>
            }
            @if (payment.payerPhoneMasked) {
              <p class="hint">{{ 'payments.number' | transloco: { phone: payment.payerPhoneMasked } }}</p>
            }
            @for (refund of payment.refunds; track refund.id) {
              <p class="payments__refund">
                {{ 'payments.refundLine' | transloco: { amount: (refund.amountXof | xof), status: ('ui.refundStatus.' + refund.status | transloco), cause: ('ui.refundCause.' + refund.cause | transloco) } }}
              </p>
            }
            <div class="actions">
              <a mat-stroked-button class="payments__open" [routerLink]="['/rendez-vous', payment.appointmentId, 'paiement']">{{ 'payments.detail' | transloco }}</a>
            </div>
          </li>
        }
      </ul>
      @if (items().length === 0 && !error()) {
        <app-ui-empty-state icon="payments" [message]="'payments.empty' | transloco" />
      }
      @if (items().length < total()) {
        <button mat-button type="button" class="payments__more" (click)="load(page + 1)">{{ 'payments.more' | transloco }}</button>
      }
    }
  `,
  styleUrl: '../../appointments/appointments.scss',
  styles: `
    .payments {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .payments__item p {
      margin-block: var(--hy-space-4);
    }

    .payments__item app-ui-status-badge {
      margin-inline-start: var(--hy-space-8);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyPaymentsComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  protected readonly people = inject(BookingPeople);

  protected readonly severity = paymentSeverity;
  protected readonly items = signal<Payment[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected page = 0;

  ngOnInit(): Promise<void> {
    return this.load(1);
  }

  protected async load(page: number): Promise<void> {
    this.loading.set(page === 1);
    this.error.set(null);
    try {
      const [result] = await Promise.all([this.api.invoke(listMyPayments, { page, pageSize: PAGE_SIZE }), this.people.load()]);
      this.items.set(page === 1 ? result.items : [...this.items(), ...result.items]);
      this.total.set(result.totalCount);
      this.page = page;
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    } finally {
      this.loading.set(false);
    }
  }

  protected dateTime(iso: string): string {
    const lang = this.transloco.getActiveLang();
    return `${abidjanDateLong(iso, lang)}, ${abidjanTime(iso, lang)}`;
  }
}
