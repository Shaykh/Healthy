import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { PlatformPaymentDetail } from '@healthy/shared/api';
import { mergeTranslations, provideTestTransloco } from '@healthy/shared/i18n';

import enApp from '../../../../../public/i18n/en.json';
import enShared from '../../../../../../shared/i18n/assets/en.json';
import { PlatformPaymentsService } from '../platform-payments.service';
import { PlatformPaymentDetailComponent } from './platform-payment-detail.component';

const detail = (over: Partial<PlatformPaymentDetail> = {}): PlatformPaymentDetail => ({
  id: 'pay1',
  appointmentId: 'a1',
  appointmentCode: 'RV-7K2',
  establishmentId: 'e1',
  amountXof: 15000,
  channel: 'orange',
  payerPhoneMasked: '+225 ** ** ** 05',
  provider: 'simulator',
  providerReference: 'SIM-1',
  status: 'succeeded',
  refundedAmountXof: 0,
  refunds: [{ id: 'r1', paymentId: 'pay1', amountXof: 15000, cause: 'cancellation', status: 'pending', createdAt: '2026-03-10T11:00:00Z' }],
  alerts: ['refund_pending_too_long'],
  providerFeeXof: 0,
  platformCommissionXof: 0,
  createdAt: '2026-03-10T09:30:00Z',
  completedAt: '2026-03-10T09:33:00Z',
  transitions: [
    { kind: 'transition', toStatus: 'initiated', source: 'request', occurredAt: '2026-03-10T09:30:00Z' },
    { kind: 'transition', fromStatus: 'pending', toStatus: 'succeeded', source: 'polling', occurredAt: '2026-03-10T09:33:00Z' },
  ],
  ...over,
});

class FakePayments {
  readonly read: string[] = [];
  answer: () => Promise<PlatformPaymentDetail> = () => Promise.resolve(detail());
  get(id: string): Promise<PlatformPaymentDetail> {
    this.read.push(id);
    return this.answer();
  }
  names: Record<string, string> = { e1: 'Clinique Plateau' };
  establishmentNames(): Promise<Record<string, string>> {
    return Promise.resolve(this.names);
  }
}

describe('PlatformPaymentDetailComponent (US-069, RG-069, RG-071)', () => {
  let api: FakePayments;

  beforeEach(() => {
    api = new FakePayments();
  });

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: mergeTranslations(enShared, enApp) }),
        { provide: PlatformPaymentsService, useValue: api },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 'pay1' }) } } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(PlatformPaymentDetailComponent);
    for (let i = 0; i < 3; i++) {
      await fixture.whenStable();
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 0));
    }
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_APayment_When_Opened_Then_AlertsFeesRefundsAndTransitionsWithTheirSourceAreShownOnce', async () => {
    const el = await create();

    expect(api.read).toEqual(['pay1']);
    expect(el.textContent).toContain(enApp.platformPayments.alerts.refund_pending_too_long);
    expect(el.textContent).toContain('Clinique Plateau');
    expect(el.textContent).toContain(enApp.platformPayments.detail.providerFee);
    expect(el.textContent).toContain(enApp.platformPayments.detail.commission);
    expect(el.textContent).toContain('0\u00a0FCFA');
    expect(el.textContent).toContain(enShared.ui.refundCause.cancellation);
    const rows = el.querySelectorAll('[data-testid="transition"]');
    expect(rows).toHaveLength(2);
    expect(rows[1].textContent).toContain(enApp.platformPayments.source.polling);
    expect(rows[1].textContent).toContain(enShared.ui.paymentStatus.pending);
    expect(rows[1].textContent).toContain(enShared.ui.paymentStatus.succeeded);
  });

  it('Given_ALateSuccessAndAFailure_When_Opened_Then_BothAreSpelledOut', async () => {
    api.answer = () =>
      Promise.resolve(
        detail({
          status: 'failed',
          failureReason: 'timeout',
          payerPhoneMasked: undefined,
          providerReference: undefined,
          provider: undefined,
          completedAt: undefined,
          appointmentCode: undefined,
          refunds: [],
          alerts: [],
          transitions: [{ kind: 'late_success', toStatus: 'failed', source: 'webhook', occurredAt: '2026-03-10T09:50:00Z' }],
        }),
      );

    const el = await create();

    expect(el.textContent).toContain(enShared.ui.paymentFailure.timeout);
    expect(el.textContent).toContain(enApp.platformPayments.detail.lateSuccess);
    expect(el.textContent).toContain(enApp.platformPayments.detail.noRefund);
  });

  it('Given_AnUnknownEstablishment_When_Opened_Then_ItsIdentifierIsShown', async () => {
    api.names = {};

    const el = await create();

    expect(el.textContent).toContain('e1');
  });

  it('Given_AnUnknownPayment_When_Opened_Then_TheMessageIsShown', async () => {
    api.answer = () => Promise.reject(new HttpErrorResponse({ status: 404, error: { code: 'payment.not_found' } }));

    const el = await create();

    expect(el.querySelector('[data-testid="error"]')?.textContent).toContain(enShared.errors.payment.not_found);
  });
});
