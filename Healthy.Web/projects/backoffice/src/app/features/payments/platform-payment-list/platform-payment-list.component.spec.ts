import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { PagedPlatformPayments, PlatformPayment } from '@healthy/shared/api';
import { mergeTranslations, provideTestTransloco } from '@healthy/shared/i18n';

import enApp from '../../../../../public/i18n/en.json';
import enShared from '../../../../../../shared/i18n/assets/en.json';
import { PlatformPaymentFilters, PlatformPaymentsService } from '../platform-payments.service';
import { PlatformPaymentListComponent } from './platform-payment-list.component';

const payment = (over: Partial<PlatformPayment> = {}): PlatformPayment => ({
  id: 'pay1',
  appointmentId: 'a1',
  appointmentCode: 'RV-7K2',
  establishmentId: 'e1',
  amountXof: 15000,
  channel: 'mtn',
  payerPhoneMasked: '+225 ** ** ** 05',
  status: 'pending',
  refundedAmountXof: 0,
  refunds: [],
  alerts: ['pending_too_long', 'refund_pending_too_long'],
  providerFeeXof: 0,
  platformCommissionXof: 0,
  createdAt: '2026-03-10T09:30:00Z',
  ...over,
});

class FakePayments {
  readonly lists: { page: number; filters: PlatformPaymentFilters }[] = [];
  total = 1;
  items = [payment()];
  fail = false;
  list(page: number, filters: PlatformPaymentFilters): Promise<PagedPlatformPayments> {
    this.lists.push({ page, filters });
    return this.fail ? Promise.reject(new Error('down')) : Promise.resolve({ items: this.items, page, pageSize: 20, totalCount: this.total });
  }
  names: Record<string, string> = { e1: 'Clinique Plateau' };
  establishmentNames(): Promise<Record<string, string>> {
    return Promise.resolve(this.names);
  }
}

describe('PlatformPaymentListComponent (US-069, RG-070)', () => {
  let api: FakePayments;
  let el: HTMLElement;
  let settle: () => Promise<void>;

  beforeEach(() => {
    api = new FakePayments();
  });

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideTestTransloco({ en: mergeTranslations(enShared, enApp) }), { provide: PlatformPaymentsService, useValue: api }],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(PlatformPaymentListComponent);
    el = fixture.nativeElement as HTMLElement;
    settle = async () => {
      for (let i = 0; i < 3; i++) {
        await fixture.whenStable();
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve, 0));
      }
    };
    await settle();
  };

  const set = (selector: string, value: string, event = 'input'): void => {
    const control = el.querySelector(selector) as HTMLInputElement;
    control.value = value;
    control.dispatchEvent(new Event(event));
  };

  const submit = async (): Promise<void> => {
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };

  it('Given_PaymentsWithAlerts_When_Opened_Then_EachShowsItsAlertsEstablishmentAndDetailLink', async () => {
    await create();

    const row = el.querySelector('[data-testid="payment-row"]')!;
    expect(row.textContent).toContain(enApp.platformPayments.alerts.pending_too_long);
    expect(row.textContent).toContain(enApp.platformPayments.alerts.refund_pending_too_long);
    expect(row.textContent).toContain('Clinique Plateau');
    expect(row.textContent).toContain('15,000\u00a0FCFA');
    expect(row.textContent).toContain('+225 ** ** ** 05');
    expect(row.textContent).toContain(enShared.ui.paymentStatus.pending);
    expect(row.querySelector('a')!.getAttribute('href')).toBe('/payments/pay1');
    expect(api.lists).toEqual([{ page: 1, filters: {} }]);
  });

  it('Given_Filters_When_Applied_Then_SentWithAnInclusiveEndDay', async () => {
    await create();

    set('.platform-payments__alert', 'refund_failed', 'change');
    set('.platform-payments__status', 'failed', 'change');
    set('.platform-payments__from', '2026-03-01');
    set('.platform-payments__to', '2026-03-10');
    await submit();

    expect(api.lists.at(-1)).toEqual({
      page: 1,
      filters: { alert: 'refund_failed', status: 'failed', from: '2026-03-01T00:00:00.000Z', to: '2026-03-11T00:00:00.000Z' },
    });
  });

  it('Given_NoFilter_When_Applied_Then_NoneIsSent', async () => {
    await create();

    await submit();

    expect(api.lists.at(-1)).toEqual({ page: 1, filters: {} });
  });

  it('Given_NoNameNoCodeNoPhone_When_Opened_Then_TheIdentifierIsShown', async () => {
    api.names = {};
    api.items = [payment({ appointmentCode: undefined, payerPhoneMasked: undefined, alerts: [] })];
    await create();

    const row = el.querySelector('[data-testid="payment-row"]')!;
    expect(row.textContent).toContain('e1');
    expect(row.querySelector('a')!.getAttribute('aria-label')).not.toContain('undefined');
  });

  it('Given_AnEndBeforeTheStart_When_Applied_Then_BlockedWithAMessage', async () => {
    await create();

    set('.platform-payments__from', '2026-03-10');
    set('.platform-payments__to', '2026-03-01');
    await submit();

    expect(api.lists).toHaveLength(1);
    expect(el.textContent).toContain(enApp.platformPayments.filters.invalidPeriod);
  });

  it('Given_SeveralPages_When_NextThenPrevious_Then_ThosePagesAreRead', async () => {
    api.total = 41;
    await create();

    (el.querySelector('[data-testid="next-page"]') as HTMLButtonElement).click();
    await settle();
    (el.querySelector('[data-testid="previous-page"]') as HTMLButtonElement).click();
    await settle();

    expect(api.lists.map((l) => l.page)).toEqual([1, 2, 1]);
  });

  it('Given_NoPayment_When_Opened_Then_TheEmptyState', async () => {
    api.items = [];
    api.total = 0;
    await create();

    expect(el.textContent).toContain(enApp.platformPayments.empty);
  });

  it('Given_AFailure_When_Opened_Then_TheMessageIsShownWithoutRows', async () => {
    api.fail = true;
    await create();

    expect(el.querySelector('[data-testid="error"]')).not.toBeNull();
    expect(el.querySelector('[data-testid="payment-row"]')).toBeNull();
  });
});
