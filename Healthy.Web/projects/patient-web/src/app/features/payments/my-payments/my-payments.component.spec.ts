import { Routes } from '@angular/router';

import { listMyPayments, Payment } from '@healthy/shared/api';

import { openScreen, patientApi } from '../../../testing/appointments';
import { problem } from '../../../testing/problem';
import { SHARED, T } from '../../../testing/translations';
import { MyPaymentsComponent } from './my-payments.component';

const ROUTES: Routes = [{ path: 'paiements', component: MyPaymentsComponent }];

const payment = (over: Partial<Payment> = {}): Payment => ({
  id: 'pay-1',
  appointmentId: 'r-1',
  appointmentCode: 'RV-7K2',
  patientId: 'me',
  amountXof: 5000,
  channel: 'orange',
  status: 'succeeded',
  payerPhoneMasked: '+225********07',
  refundedAmountXof: 0,
  refunds: [],
  createdAt: '2026-01-05T10:00:00Z',
  ...over,
});

const page = (items: Payment[], totalCount = items.length) => ({ items, page: 1, pageSize: 20, totalCount });

describe('MyPaymentsComponent', () => {
  it('Given_PaymentsOfMineAndMyChild_When_Opened_Then_EachShowsPersonStatusMaskedNumberAndLink', async () => {
    const api = patientApi().on(listMyPayments, () =>
      page([
        payment(),
        payment({
          id: 'pay-2',
          appointmentId: 'r-2',
          appointmentCode: 'RV-AAA',
          patientId: 'child',
          channel: 'card',
          payerPhoneMasked: undefined,
          status: 'refunded',
          refundedAmountXof: 5000,
          refunds: [{ id: 'f-1', paymentId: 'pay-2', amountXof: 5000, status: 'succeeded', cause: 'cancellation', createdAt: '2026-01-06T10:00:00Z' }],
        }),
      ]),
    );

    const { ui } = await openScreen(api, ROUTES, '/paiements');

    const items = Array.from(ui.el.querySelectorAll('.payments__item')).map((item) => item.textContent ?? '');
    expect(items).toHaveLength(2);
    expect(items[0]).toContain('5,000\u00a0FCFA');
    expect(items[0]).toContain('+225********07');
    expect(items[0]).toContain(SHARED.ui.paymentStatus.succeeded);
    expect(items[1]).toContain('Aya Koné');
    expect(items[1]).toContain(SHARED.ui.refundCause.cancellation);
    expect(ui.el.querySelector('.payments__open')?.getAttribute('href')).toBe('/rendez-vous/r-1/paiement');
  });

  it('Given_MoreThanAPage_When_MoreIsAsked_Then_TheNextPageIsAppended', async () => {
    const api = patientApi().on(listMyPayments, (params: { page: number }) => page([payment({ id: `pay-${params.page}` })], 2));
    const { ui } = await openScreen(api, ROUTES, '/paiements');

    await ui.click('.payments__more');

    expect(ui.el.querySelectorAll('.payments__item')).toHaveLength(2);
    expect(ui.el.querySelector('.payments__more')).toBeNull();
  });

  it('Given_NoPayment_When_Opened_Then_TheEmptyStateIsShown', async () => {
    const { ui } = await openScreen(patientApi().on(listMyPayments, () => page([])), ROUTES, '/paiements');

    expect(ui.text('app-ui-empty-state')).toContain(T.payments.empty);
  });

  it('Given_AFailure_When_Opened_Then_TheMessageAndARetryAreShown', async () => {
    const api = patientApi().on(listMyPayments, () => {
      throw problem(503, 'common.internal');
    });
    const { ui } = await openScreen(api, ROUTES, '/paiements');
    expect(ui.el.querySelector('.payments__error')).not.toBeNull();

    api.on(listMyPayments, () => page([payment()]));
    await ui.click('.payments__retry');

    expect(ui.el.querySelectorAll('.payments__item')).toHaveLength(1);
  });

  it('Given_AFailureOnTheNextPage_When_MoreIsAsked_Then_TheMessageIsShown', async () => {
    const api = patientApi().on(listMyPayments, () => page([payment()], 2));
    const { ui } = await openScreen(api, ROUTES, '/paiements');
    api.on(listMyPayments, () => {
      throw problem(503, 'common.internal');
    });

    await ui.click('.payments__more');

    expect(ui.el.querySelector('.payments__error')).not.toBeNull();
  });
});
