import { Routes } from '@angular/router';

import { Appointment, getAppointment, initiatePayment, listMyPayments, Payment } from '@healthy/shared/api';

import { appointment, openScreen, patientApi, Screen } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { FakeTicker, provideFakeTicker } from '../../../testing/ticker';
import { SHARED, T } from '../../../testing/translations';
import { PaymentComponent } from './payment.component';

const ROUTES: Routes = [{ path: 'rendez-vous/:id/paiement', component: PaymentComponent }];

const pending = (over: Partial<Appointment> = {}): Appointment =>
  appointment({ status: 'pending_payment', paymentMode: 'online', onlineAmountXof: 5000, onlineAmountKind: 'deposit', holdRemainingSeconds: 600, ...over });

const payment = (over: Partial<Payment> = {}): Payment => ({
  id: 'pay-1',
  appointmentId: 'r-1',
  appointmentCode: 'RV-7K2',
  amountXof: 5000,
  channel: 'orange',
  status: 'pending',
  payerPhoneMasked: '+225********01',
  refundedAmountXof: 0,
  refunds: [],
  createdAt: '2026-01-01T10:00:00Z',
  ...over,
});

/** État du serveur, modifiable en cours de test. */
interface Server {
  appointment: Appointment;
  payments: Payment[];
}

const serverApi = (server: Server): FakeApi =>
  patientApi()
    .on(getAppointment, () => server.appointment)
    .on(listMyPayments, () => ({ items: server.payments, page: 1, pageSize: 20, totalCount: server.payments.length }));

describe('PaymentComponent', () => {
  let ticker: FakeTicker;
  let server: Server;
  let api: FakeApi;
  let screen: Screen;

  beforeEach(() => {
    ticker = new FakeTicker();
    server = { appointment: pending(), payments: [] };
    api = serverApi(server);
    sessionStorage.clear();
    localStorage.clear();
  });

  const open = async (): Promise<Screen['ui']> => {
    screen = await openScreen(api, ROUTES, '/rendez-vous/r-1/paiement', [provideFakeTicker(ticker)]);
    return screen.ui;
  };
  const advance = (ms: number): Promise<void> => ticker.advance(ms, () => screen.ui.settle());
  const fillAndPay = async (channel: string, phone?: string): Promise<void> => {
    await screen.ui.check(`input[value="${channel}"]`, true);
    if (phone !== undefined) {
      await screen.ui.fill('.payment__phone', phone);
    }
    await screen.ui.submit('.payment__form');
  };
  const keys = (): string[] => api.paramsOf(initiatePayment).map((p) => (p as { 'Idempotency-Key': string })['Idempotency-Key']);

  it('Given_APendingAppointment_When_Opened_Then_AmountCountdownAndChannelsAreShown', async () => {
    const ui = await open();

    expect(ui.text('.payment__amount')).toContain('5,000\u00a0FCFA');
    expect(ui.text('.payment__amount')).toContain(T.payments.kind.deposit);
    expect(ui.text('.payment__countdown')).toContain('10:00');
    const channels = Array.from(ui.el.querySelectorAll<HTMLInputElement>('input[name="channel"]')).map((i) => i.value);
    expect(channels).toEqual(['orange', 'mtn', 'moov', 'wave', 'card']);
    expect(ui.el.querySelector('img')).toBeNull();
  });

  it('Given_TheCountdown_When_TimePasses_Then_ItFollowsTheServerRemainingTimeAndReadsAgainAtZero', async () => {
    server.appointment = pending({ holdRemainingSeconds: 3 });
    const ui = await open();

    await advance(1000);
    expect(ui.text('.payment__countdown')).toContain('0:02');

    server.appointment = pending({ status: 'expired', holdRemainingSeconds: undefined });
    await advance(2000);

    expect(ui.text('.payment__status')).toContain(T.payments.expired);
    expect(ui.el.querySelector('.payment__form')).toBeNull();
  });

  it('Given_AChannelAndANumber_When_Paid_Then_InitiatedAndWaitingIsShownWithTheMaskedNumber', async () => {
    api.on(initiatePayment, () => {
      server.payments = [payment()];
      return server.payments[0];
    });
    const ui = await open();

    await fillAndPay('orange', '+225 07 00 00 00 01');

    expect(api.paramsOf(initiatePayment)).toEqual([
      { 'Idempotency-Key': expect.any(String), body: { appointmentId: 'r-1', channel: 'orange', payerPhone: '+2250700000001' } },
    ]);
    expect(ui.text('.payment__status')).toContain('+225********01');
    expect(ui.el.querySelector('.payment__form')).toBeNull();
  });

  it('Given_APayment_When_Initiated_Then_ThePayerNumberIsStoredNowhere', async () => {
    api.on(initiatePayment, () => {
      throw problem(503, 'common.internal');
    });
    await open();

    await fillAndPay('orange', '+2250700000001');

    for (const storage of [sessionStorage, localStorage]) {
      const content = Object.keys(storage).map((key) => key + storage.getItem(key)).join();
      expect(content).not.toContain('0700000001');
    }
  });

  it.each([
    ['orange', '0700000001', T.payments.phoneInvalid],
    ['mtn', '', T.payments.phoneInvalid],
  ])('Given_ABadNumber_When_Paid_Then_RefusedLocally (%s %s)', async (channel, phone, message) => {
    const ui = await open();

    await fillAndPay(channel, phone);

    expect(ui.text('.payment__error')).toContain(message);
    expect(api.paramsOf(initiatePayment)).toEqual([]);
  });

  it('Given_NoChannel_When_Submitted_Then_RefusedLocally', async () => {
    const ui = await open();

    await ui.submit('.payment__form');

    expect(ui.text('.payment__error')).toContain(T.payments.channelRequired);
  });

  it('Given_Card_When_Paid_Then_NoNumberAndTheProviderPageIsALinkInANewTab', async () => {
    api.on(initiatePayment, () => {
      server.payments = [payment({ channel: 'card', payerPhoneMasked: undefined, redirectUrl: 'https://pay.test/c/1' })];
      return server.payments[0];
    });
    const ui = await open();

    await ui.check('input[value="card"]', true);
    expect(ui.el.querySelector('.payment__phone')).toBeNull();
    await ui.submit('.payment__form');

    expect(api.paramsOf(initiatePayment)).toEqual([{ 'Idempotency-Key': expect.any(String), body: { appointmentId: 'r-1', channel: 'card' } }]);
    const link = ui.el.querySelector<HTMLAnchorElement>('.payment__redirect') as HTMLAnchorElement;
    expect(link.href).toBe('https://pay.test/c/1');
    expect(link.target).toBe('_blank');
    expect(link.rel).toContain('noopener');
  });

  it('Given_APendingPayment_When_TheServerConfirms_Then_SuccessIsShownOnlyThen', async () => {
    server.payments = [payment()];
    const ui = await open();
    expect(ui.text('.payment__status')).not.toContain(T.payments.success);

    server.payments = [payment({ status: 'succeeded' })];
    await advance(5000);
    expect(ui.text('.payment__status')).toContain(T.payments.confirming);

    server.appointment = pending({ status: 'confirmed', holdRemainingSeconds: undefined });
    await advance(5000);

    expect(ui.text('.payment__status')).toContain(T.payments.success);
    expect(ticker.size).toBe(0);
  });

  it('Given_AFailedPayment_When_Opened_Then_TheReasonAndAnotherTryAreOffered', async () => {
    server.payments = [payment({ status: 'failed', failureReason: 'declined' })];

    const ui = await open();

    expect(ui.text('.payment__failed')).toContain(SHARED.ui.paymentFailure.declined);
    expect(ui.el.querySelector('.payment__form')).not.toBeNull();
  });

  it('Given_AnImmediateRefusal_When_Retried_Then_ANewKeyIsUsed', async () => {
    api.on(initiatePayment, () => {
      server.payments = [payment({ status: 'failed', failureReason: 'declined' })];
      return server.payments[0];
    });
    const ui = await open();

    await fillAndPay('orange', '+2250700000001');
    expect(ui.text('.payment__failed')).toContain(SHARED.ui.paymentFailure.declined);
    await fillAndPay('orange', '+2250700000001');

    expect(new Set(keys()).size).toBe(2);
  });

  it('Given_AnUnknownOutcome_When_TheSameAttemptIsSentAgain_Then_TheSameKeyIsUsed_AndANewOneForAnotherAttempt', async () => {
    api.on(initiatePayment, () => {
      throw problem(503, 'common.internal');
    });
    await open();

    await fillAndPay('orange', '+2250700000001');
    await screen.ui.submit('.payment__form');
    await fillAndPay('mtn');

    const [first, second, third] = keys();
    expect(second).toBe(first);
    expect(third).not.toBe(first);
  });

  it('Given_AnAppointmentNotYetKnownByPayment_When_Paid_Then_RetriedAutomaticallyWithNewKeys', async () => {
    let calls = 0;
    api.on(initiatePayment, () => {
      calls++;
      if (calls < 3) {
        throw problem(409, 'payment.appointment_not_ready');
      }
      server.payments = [payment()];
      return server.payments[0];
    });
    const ui = await open();

    await fillAndPay('orange', '+2250700000001');
    expect(ui.text('.payment__preparing')).toContain(T.payments.preparing);
    await advance(2000);
    await advance(2000);

    expect(calls).toBe(3);
    expect(new Set(keys()).size).toBe(3);
    expect(ui.text('.payment__status')).toContain('+225********01');
  });

  it('Given_AnAppointmentNeverKnown_When_Paid_Then_TheRetriesAreBounded', async () => {
    api.on(initiatePayment, () => {
      throw problem(409, 'payment.appointment_not_ready');
    });
    const ui = await open();

    await fillAndPay('orange', '+2250700000001');
    await advance(15_000);

    expect(api.paramsOf(initiatePayment)).toHaveLength(6);
    expect(ui.text('.payment__error')).toContain(SHARED.errors.payment.appointment_not_ready);
    expect(screen.notifications.summaries('error')).toContain(SHARED.errors.payment.appointment_not_ready);
  });

  it.each(['already_in_progress', 'already_paid', 'appointment_not_payable'] as const)(
    'Given_AConflict_When_Paid_Then_TheMessageAndTheFreshStateAreShown (%s)',
    async (code) => {
      api.on(initiatePayment, () => {
        throw problem(409, `payment.${code}`);
      });
      const ui = await open();

      await fillAndPay('orange', '+2250700000001');

      expect(ui.text('.payment__error')).toContain(SHARED.errors.payment[code]);
      expect(api.paramsOf(getAppointment)).toHaveLength(2);
    },
  );

  it('Given_NoConnection_When_Paid_Then_RefusedWithAMessage', async () => {
    const online = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    const ui = await open();

    await fillAndPay('orange', '+2250700000001');

    expect(ui.text('.payment__error')).toContain(T.payments.offline);
    expect(api.paramsOf(initiatePayment)).toEqual([]);
    online.mockRestore();
  });

  it('Given_AFailingRefresh_When_Polling_Then_TheStateIsMarkedAsPossiblyStaleAndCanBeRefreshed', async () => {
    server.payments = [payment()];
    const ui = await open();
    api.on(getAppointment, () => {
      throw problem(503, 'common.internal');
    });

    await advance(5000);
    expect(ui.text('.payment__stale')).toContain(T.payments.stale);

    api.on(getAppointment, () => server.appointment);
    await ui.click('.payment__refresh');
    expect(ui.el.querySelector('.payment__stale')).toBeNull();
  });

  it.each([
    ['pending_payment', [], true],
    ['pending_payment', [payment({ status: 'succeeded' })], false],
    ['confirmed', [payment({ status: 'succeeded' })], false],
    ['cancelled', [], false],
    ['expired', [], false],
  ] as const)('Given_AStatusAndPayments_When_Opened_Then_TheAmountIsDueOnlyWhileItCanBePaid (%s, %j)', async (status, payments, due) => {
    server.appointment = pending({ status, holdRemainingSeconds: status === 'pending_payment' ? 600 : undefined });
    server.payments = [...payments];

    const ui = await open();

    const label = (due ? T.payments.amount : T.payments.amountPlain).split('{{')[0].trim();
    expect(ui.text('.payment__amount').trim().startsWith(label)).toBe(true);
    expect(ui.text('.payment__amount')).toContain('5,000');
  });

  it.each([
    ['cancelled', T.payments.cancelled],
    ['confirmed', T.payments.confirmed],
  ] as const)('Given_AStatus_When_Opened_Then_NoFormAndTheStateIsShown (%s)', async (status, text) => {
    server.appointment = pending({ status, holdRemainingSeconds: undefined });

    const ui = await open();

    expect(ui.text('.payment__status')).toContain(text);
    expect(ui.el.querySelector('.payment__form')).toBeNull();
  });

  it('Given_AnExpiredAppointmentWithARefundedLatePayment_When_Opened_Then_TheRefundIsShown', async () => {
    server.appointment = pending({ status: 'expired', holdRemainingSeconds: undefined });
    server.payments = [
      payment({
        status: 'refunded',
        refundedAmountXof: 5000,
        refunds: [{ id: 'f-1', paymentId: 'pay-1', amountXof: 5000, status: 'succeeded', cause: 'unapplied_payment', createdAt: '2026-01-01T10:00:00Z' }],
      }),
    ];

    const ui = await open();

    expect(ui.text('.payment__refunds')).toContain(SHARED.ui.refundCause.unapplied_payment);
  });

  it('Given_AnExpiredAppointmentWithALatePayment_When_Opened_Then_ItSaysWhatHappensNext', async () => {
    server.appointment = pending({ status: 'expired', holdRemainingSeconds: undefined });
    server.payments = [payment({ status: 'succeeded' })];

    const ui = await open();

    expect(ui.text('.payment__status')).toContain(T.payments.latePaid);
  });

  it('Given_AnOnSiteAppointment_When_Opened_Then_NothingToPayOnline', async () => {
    server.appointment = appointment();

    const ui = await open();

    expect(ui.text('.payment__status')).toContain(T.payments.onSite);
    expect(ui.el.querySelector('.payment__form')).toBeNull();
  });

  it('Given_AnAppointmentOutOfScope_When_Opened_Then_TheNotFoundMessageIsShown', async () => {
    api.on(getAppointment, () => {
      throw problem(404, 'appointment.not_found');
    });

    const ui = await open();

    expect(ui.text('.payment__load-error')).toContain(SHARED.errors.appointment.not_found);
  });

  it('Given_ALeftScreen_When_Destroyed_Then_NothingIsReadAnymore', async () => {
    server.payments = [payment()];
    await open();

    await screen.harness.navigateByUrl('/elsewhere');
    await screen.ui.settle();

    expect(ticker.size).toBe(0);
  });

  it('Given_NoTimeLeftButStillAwaited_When_Opened_Then_TheStateIsBeingCheckedAndReadAgain', async () => {
    server.appointment = pending({ holdRemainingSeconds: 0 });
    const ui = await open();
    expect(ui.text('.payment__status')).toContain(T.payments.deadline);
    expect(ui.el.querySelector('.payment__form')).toBeNull();

    server.appointment = pending({ status: 'expired', holdRemainingSeconds: undefined });
    await advance(5000);

    expect(ui.text('.payment__status')).toContain(T.payments.expired);
  });

  it('Given_AnImmediateFailureWithoutAReason_When_Paid_Then_AProviderIncidentIsAnnounced', async () => {
    api.on(initiatePayment, () => {
      server.payments = [payment({ status: 'failed' })];
      return server.payments[0];
    });
    const ui = await open();

    await fillAndPay('orange', '+2250700000001');

    expect(ui.text('.payment__failed')).toContain(SHARED.ui.paymentFailure.provider_error);
    expect(screen.notifications.summaries('error')[0]).toContain(SHARED.ui.paymentFailure.provider_error);
  });

  it('Given_AnAutomaticRetryWaiting_When_TheScreenIsLeft_Then_NothingMoreIsSent', async () => {
    api.on(initiatePayment, () => {
      throw problem(409, 'payment.appointment_not_ready');
    });
    await open();
    await fillAndPay('orange', '+2250700000001');

    await screen.harness.navigateByUrl('/elsewhere');
    await advance(5000);

    expect(api.paramsOf(initiatePayment)).toHaveLength(1);
    expect(ticker.size).toBe(0);
  });
});
