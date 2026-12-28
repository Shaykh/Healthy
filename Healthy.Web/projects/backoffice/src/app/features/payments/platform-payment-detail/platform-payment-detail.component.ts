import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { PlatformPaymentDetail } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { InfoListComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { formatInstant, formatXof, paymentSeverity, refundSeverity } from '../platform-payment-format';
import { PlatformPaymentsService } from '../platform-payments.service';

/** Détail d'un paiement : alertes, frais, commission, remboursements et journal des transitions avec leur source (RG-069, RG-071). */
@Component({
  selector: 'app-platform-payment-detail',
  imports: [TranslocoPipe, InfoListComponent, NoticeComponent, PageHeaderComponent, SectionCardComponent, StatusBadgeComponent],
  templateUrl: './platform-payment-detail.component.html',
  styleUrl: './platform-payment-detail.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformPaymentDetailComponent {
  private readonly api = inject(PlatformPaymentsService);
  private readonly transloco = inject(TranslocoService);
  private readonly paymentId = inject(ActivatedRoute).snapshot.paramMap.get('id') as string;

  readonly severity = paymentSeverity;
  readonly refundStatusSeverity = refundSeverity;
  readonly payment = signal<PlatformPaymentDetail | null>(null);
  readonly establishment = signal('');
  readonly error = signal<string | null>(null);

  constructor() {
    // Une seule lecture par ouverture : chaque consultation est journalisée par le serveur.
    void this.load();
  }

  money(amount: number): string {
    return formatXof(amount, this.transloco.getActiveLang());
  }

  date(iso: string): string {
    return formatInstant(iso, this.transloco.getActiveLang());
  }

  private async load(): Promise<void> {
    try {
      const payment = await this.api.get(this.paymentId);
      this.payment.set(payment);
      const names = await this.api.establishmentNames([payment.establishmentId]);
      this.establishment.set(names[payment.establishmentId] ?? payment.establishmentId);
    } catch (err) {
      this.error.set(httpErrorDetail(err, this.transloco));
    }
  }
}
