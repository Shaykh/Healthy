import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getPayment, listEstablishmentPayments, Payment, refundPayment } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, SHARED, T } from '../../testing/translations';
import { PaymentsComponent } from './payments.component';

const E = '11111111-1111-4111-8111-111111111111';

const payment = (over: Partial<Payment> = {}): Payment => ({
  id: 'pay1',
  appointmentId: 'a1',
  appointmentCode: 'RV-7K2',
  amountXof: 15000,
  channel: 'orange',
  payerPhoneMasked: '+225 ** ** ** 06',
  status: 'succeeded',
  refundedAmountXof: 0,
  refunds: [],
  createdAt: '2026-03-10T09:30:00Z',
  ...over,
});

describe('PaymentsComponent (US-068, RG-072, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<PaymentsComponent>;
  let ui: ScreenHarness;
  let notifications: FakeNotifications;
  let listed: Payment[];
  let detail: Payment;

  beforeEach(async () => {
    sessionStorage.clear();
    listed = [payment()];
    detail = payment();
    notifications = new FakeNotifications();
    api = new FakeApi()
      .on(listEstablishmentPayments, () => ({ items: listed, page: 1, pageSize: 20, totalCount: listed.length }))
      .on(getPayment, () => detail)
      .on(refundPayment, () => ({ id: 'r1', paymentId: 'pay1', amountXof: 5000, cause: 'manual', status: 'requested', createdAt: '2026-03-11T08:00:00Z' }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(E);
  });

  afterEach(() => sessionStorage.clear());

  const open = async (): Promise<void> => {
    fixture = TestBed.createComponent(PaymentsComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  const openDetail = async (): Promise<void> => {
    await open();
    await ui.click('.payments__open');
  };

  const refund = async (amount: string, reason: string): Promise<void> => {
    await ui.fill('.payment-panel__amount', amount);
    await ui.fill('.payment-panel__reason', reason);
    await ui.submit('.payment-panel__form');
  };

  const sent = (): { paymentId: string; 'Idempotency-Key': string; 'X-Establishment-Id': string; body: unknown }[] =>
    api.paramsOf(refundPayment) as never;

  it('Given_Payments_When_Opened_Then_EachShowsDateCodeAmountChannelMaskedPhoneAndStatus', async () => {
    await open();

    const row = ui.text('.payments__item');
    expect(row).toContain('RV-7K2');
    expect(row).toContain('15,000\u00a0FCFA');
    expect(row).toContain(SHARED.ui.paymentChannel.orange);
    expect(row).toContain('+225 ** ** ** 06');
    expect(row).toContain(SHARED.ui.paymentStatus.succeeded);
    expect(api.paramsOf(listEstablishmentPayments)[0]).toEqual({ 'X-Establishment-Id': E, page: 1, pageSize: 20 });
  });

  it('Given_NoPayment_When_Opened_Then_TheEmptyStateIsShown', async () => {
    listed = [];
    await open();

    expect(ui.el.textContent).toContain(T.payments.empty);
  });

  it('Given_Filters_When_Applied_Then_SentWithAnInclusiveEndDay', async () => {
    await open();

    await ui.fill('.payments__status', 'refunded', 'change');
    await ui.fill('.payments__code', ' RV-7K2 ');
    await ui.fill('.payments__from', '2026-03-01');
    await ui.fill('.payments__to', '2026-03-10');
    await ui.submit('.payments__filters');

    expect(api.paramsOf(listEstablishmentPayments).at(-1)).toEqual({
      'X-Establishment-Id': E,
      page: 1,
      pageSize: 20,
      status: 'refunded',
      appointmentCode: 'RV-7K2',
      from: '2026-03-01T00:00:00.000Z',
      to: '2026-03-11T00:00:00.000Z',
    });
  });

  it('Given_AnEndBeforeTheStart_When_Applied_Then_BlockedWithAMessage', async () => {
    await open();
    const before = api.paramsOf(listEstablishmentPayments).length;

    await ui.fill('.payments__from', '2026-03-10');
    await ui.fill('.payments__to', '2026-03-01');
    await ui.submit('.payments__filters');

    expect(api.paramsOf(listEstablishmentPayments)).toHaveLength(before);
    expect(ui.text('.payments__error')).toContain(T.payments.filters.invalidPeriod);
  });

  it('Given_SeveralPages_When_NextThenPrevious_Then_ThosePagesAreRead', async () => {
    api.on(listEstablishmentPayments, () => ({ items: listed, page: 1, pageSize: 20, totalCount: 41 }));
    await open();

    await ui.click('.payments__next');
    expect(api.paramsOf(listEstablishmentPayments).at(-1)).toMatchObject({ page: 2 });
    await ui.click('.payments__previous');
    expect(api.paramsOf(listEstablishmentPayments).at(-1)).toMatchObject({ page: 1 });
  });

  it('Given_APayment_When_Opened_Then_RefundsShowTheirReasonAndTheReasonHelpForbidsHealthData', async () => {
    detail = payment({
      refundedAmountXof: 2000,
      refunds: [{ id: 'r0', paymentId: 'pay1', amountXof: 2000, cause: 'manual', status: 'succeeded', reason: 'geste commercial', createdAt: '2026-03-10T10:00:00Z' }],
    });
    await openDetail();

    expect(api.paramsOf(getPayment)).toEqual([{ paymentId: 'pay1' }]);
    expect(ui.text('.payment-panel__refunds')).toContain('geste commercial');
    expect(ui.text('.payment-panel__hint').trim()).toBe(T.payments.refund.reasonHint);
    expect((ui.el.querySelector('.payment-panel__reason') as HTMLTextAreaElement).maxLength).toBe(500);
    // Reste remboursable proposé par défaut.
    expect((ui.el.querySelector('.payment-panel__amount') as HTMLInputElement).value).toBe('13000');
  });

  it('Given_NoReason_When_Submitted_Then_BlockedLocally', async () => {
    await openDetail();

    await refund('5000', '   ');

    expect(sent()).toHaveLength(0);
    expect(ui.text('.payment-panel__error')).toContain(T.payments.refund.reasonRequired);
  });

  it.each(['0', '-5', '12.5', ''])('Given_AnAmountThatIsNotAPositiveWholeNumber_When_Submitted_Then_Blocked (%s)', async (amount) => {
    await openDetail();

    await refund(amount, 'geste commercial');

    expect(sent()).toHaveLength(0);
    expect(ui.text('.payment-panel__error')).toContain(T.payments.refund.amountRequired);
  });

  it('Given_AValidRequest_When_Submitted_Then_SentWithAKeyAndTheDetailAndListReloaded', async () => {
    await openDetail();
    const listCalls = api.paramsOf(listEstablishmentPayments).length;
    detail = payment({ refunds: [{ id: 'r1', paymentId: 'pay1', amountXof: 5000, cause: 'manual', status: 'requested', createdAt: '2026-03-11T08:00:00Z' }] });

    await refund('5000', '  geste commercial ');

    expect(sent()).toHaveLength(1);
    expect(sent()[0]).toMatchObject({ paymentId: 'pay1', 'X-Establishment-Id': E, body: { amountXof: 5000, reason: 'geste commercial' } });
    expect(sent()[0]['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(api.paramsOf(getPayment)).toHaveLength(2);
    expect(api.paramsOf(listEstablishmentPayments)).toHaveLength(listCalls + 1);
    expect(notifications.summaries('success')).toEqual([T.payments.refund.done]);
    // Message visible à côté du formulaire, sans défilement.
    expect(ui.text('.payment-panel__success')).toContain(T.payments.refund.done);
    expect((ui.el.querySelector('.payment-panel__amount') as HTMLInputElement).value).toBe('10000');
    expect((ui.el.querySelector('.payment-panel__reason') as HTMLTextAreaElement).value).toBe('');
  });

  it('Given_AnAmountAboveTheBalance_When_Refused_Then_TheTranslatedMessageIsShownInThePanel', async () => {
    api.on(refundPayment, () => {
      throw problem(409, 'payment.refund_exceeds_balance');
    });
    await openDetail();

    await refund('20000', 'geste commercial');

    expect(ui.text('.payment-panel__error')).toContain(ERR.payment.refund_exceeds_balance);
    expect(notifications.summaries('error')).toEqual([ERR.payment.refund_exceeds_balance]);
  });

  it.each([
    [0, 'common.internal'],
    [401, 'auth.unauthenticated'],
    [429, 'common.internal'],
    [503, 'common.internal'],
    [409, 'idempotency.in_progress'],
  ])('Given_AnUnknownOutcome_When_Retried_Then_TheSameKeyIsUsed (%i %s)', async (status, code) => {
    api.on(refundPayment, () => {
      throw problem(status, code);
    });
    await openDetail();

    await refund('5000', 'geste commercial');
    await ui.submit('.payment-panel__form');

    expect(sent()).toHaveLength(2);
    expect(sent()[1]['Idempotency-Key']).toBe(sent()[0]['Idempotency-Key']);
  });

  it('Given_AFailureWithoutStatus_When_Retried_Then_TheSameKeyIsUsed', async () => {
    api.on(refundPayment, () => {
      throw new Error('connection lost');
    });
    await openDetail();

    await refund('5000', 'geste commercial');
    await ui.submit('.payment-panel__form');

    expect(sent()[1]['Idempotency-Key']).toBe(sent()[0]['Idempotency-Key']);
  });

  it('Given_AnUnknownOutcome_When_Submitted_Then_TheRefundsAreReadAgainTheInputKeptAndACheckIsAsked', async () => {
    api.on(refundPayment, () => {
      // La demande a été traitée, la réponse s'est perdue.
      detail = payment({ refundedAmountXof: 5000, refunds: [{ id: 'r1', paymentId: 'pay1', amountXof: 5000, cause: 'manual', status: 'requested', createdAt: '2026-03-11T08:00:00Z' }] });
      throw problem(503, 'common.internal');
    });
    await openDetail();

    await refund('5000', 'geste commercial');
    await ui.settle();

    expect(ui.el.querySelectorAll('.payment-panel__refunds li')).toHaveLength(1);
    expect(ui.text('.payment-panel__verify')).toContain('check the refunds listed');
    expect((ui.el.querySelector('.payment-panel__amount') as HTMLInputElement).value).toBe('5000');
    expect((ui.el.querySelector('.payment-panel__reason') as HTMLTextAreaElement).value).toBe('geste commercial');
  });

  it('Given_ADefinitiveRefusal_When_Submitted_Then_NoCheckIsAsked', async () => {
    api.on(refundPayment, () => {
      throw problem(409, 'payment.refund_exceeds_balance');
    });
    await openDetail();

    await refund('20000', 'geste commercial');

    expect(ui.el.querySelector('.payment-panel__verify')).toBeNull();
    expect(api.paramsOf(getPayment)).toHaveLength(1);
  });

  it('Given_NoActiveEstablishment_When_Opened_Then_NothingIsRead', async () => {
    TestBed.inject(ActiveEstablishmentService).set(null as never);
    await open();

    expect(api.paramsOf(listEstablishmentPayments)).toHaveLength(0);
    expect(ui.el.querySelector('.payments__list')).toBeNull();
  });

  it('Given_ADefinitiveRefusalOrAnotherRequest_When_Submitted_Then_ANewKeyIsUsed', async () => {
    api.on(refundPayment, () => {
      throw problem(409, 'payment.refund_exceeds_balance');
    });
    await openDetail();

    await refund('20000', 'geste commercial');
    await ui.submit('.payment-panel__form');
    await refund('5000', 'geste commercial');

    expect(new Set(sent().map((p) => p['Idempotency-Key'])).size).toBe(3);
  });

  it.each<[string, Partial<Payment>]>([
    ['pending', { status: 'pending' }],
    ['failed, never collected', { status: 'failed' }],
    ['refunded', { status: 'refunded', refundedAmountXof: 15000 }],
    ['fully reserved', { refunds: [{ id: 'r', paymentId: 'pay1', amountXof: 15000, cause: 'manual', status: 'pending', createdAt: '2026-03-10T10:00:00Z' }] }],
  ])('Given_NothingToRefund_When_Opened_Then_NoForm (%s)', async (_label, over) => {
    detail = payment(over);
    await openDetail();

    expect(ui.el.querySelector('.payment-panel')).not.toBeNull();
    expect(ui.el.querySelector('.payment-panel__form')).toBeNull();
  });

  // R2 : succès tardif d'une transaction échouée dont le remboursement automatique a échoué.
  it('Given_AFailedButCollectedPayment_When_Opened_Then_TheRemainingAmountCanBeRefunded', async () => {
    detail = payment({ status: 'failed', refunds: [{ id: 'r', paymentId: 'pay1', amountXof: 15000, cause: 'unapplied_payment', status: 'failed', createdAt: '2026-03-10T10:00:00Z' }] });
    await openDetail();

    expect(ui.el.querySelector('.payment-panel__form')).not.toBeNull();
  });

  it('Given_AnOpenPayment_When_RefreshedThenClosed_Then_ReadAgainAndRemoved', async () => {
    await openDetail();

    await ui.click('.payment-panel__refresh');
    expect(api.paramsOf(getPayment)).toHaveLength(2);
    const focus = vi.spyOn(ui.el.querySelector('.payments__open') as HTMLElement, 'focus');
    await ui.click('.payment-panel__close');
    expect(ui.el.querySelector('.payment-panel')).toBeNull();
    expect(focus).toHaveBeenCalled();
  });

  it('Given_APanelClosedDuringARefresh_When_TheAnswerArrives_Then_ItStaysClosed', async () => {
    await openDetail();
    let answer: (value: Payment) => void = () => undefined;
    api.on(getPayment, () => new Promise<Payment>((resolve) => (answer = resolve)));

    (ui.el.querySelector('.payment-panel__refresh') as HTMLButtonElement).click();
    await new Promise((resolve) => setTimeout(resolve, 0));
    (ui.el.querySelector('.payment-panel__close') as HTMLButtonElement).click();
    answer(payment());
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect(ui.el.querySelector('.payment-panel')).toBeNull();
  });

  it('Given_AReadFailure_When_OpeningRefreshingOrListing_Then_TheMessageIsShown', async () => {
    await openDetail();
    api.on(getPayment, () => {
      throw problem(404, 'payment.not_found');
    });
    await ui.click('.payment-panel__refresh');
    expect(ui.text('.payments__error')).toContain(ERR.payment.not_found);
    // Un premier appui referme le détail ouvert, le second le demande de nouveau.
    await ui.click('.payments__open');
    await ui.click('.payments__open');
    expect(ui.el.querySelector('.payment-panel')).toBeNull();
    expect(ui.text('.payments__error')).toContain(ERR.payment.not_found);
    api.on(listEstablishmentPayments, () => {
      throw problem(500, 'common.internal');
    });
    await ui.submit('.payments__filters');
    expect(ui.el.querySelector('.payments__item')).toBeNull();
    expect(ui.el.querySelector('.payments__error')).not.toBeNull();
  });

  // ANO-17-007 : le détail s'ouvre sous son paiement, pas au-dessus de la liste.
  it('Given_SeveralPayments_When_OneIsOpened_Then_ItsDetailIsInItsOwnRowOnly', async () => {
    listed = [payment({ id: 'pay0', appointmentCode: 'RV-000' }), payment(), payment({ id: 'pay2', appointmentCode: 'RV-222' })];
    await open();
    const rows = Array.from(ui.el.querySelectorAll<HTMLElement>('.payments__item'));
    const buttons = Array.from(ui.el.querySelectorAll<HTMLButtonElement>('.payments__open'));

    buttons[1].click();
    await ui.settle();

    expect(ui.el.querySelectorAll('.payment-panel')).toHaveLength(1);
    expect(rows[1].querySelector('.payment-panel')).not.toBeNull();
    expect(buttons.map((b) => b.getAttribute('aria-expanded'))).toEqual(['false', 'true', 'false']);

    buttons[1].click();
    await ui.settle();
    expect(ui.el.querySelector('.payment-panel')).toBeNull();
    expect(buttons[1].getAttribute('aria-expanded')).toBe('false');
  });

  it('Given_ARefundThatTakesThePaymentOutOfTheFilteredList_When_ReadAgain_Then_TheDetailStaysAboveTheList', async () => {
    await openDetail();
    api.on(refundPayment, () => {
      listed = [payment({ id: 'pay2', appointmentCode: 'RV-222' })];
      detail = payment({ status: 'refunded', refundedAmountXof: 15000 });
      return { id: 'r1', paymentId: 'pay1', amountXof: 15000, cause: 'manual', status: 'requested', createdAt: '2026-03-11T08:00:00Z' };
    });

    await refund('15000', 'geste commercial');
    await ui.settle();

    expect(ui.text('.payment-panel')).toContain('RV-7K2');
    expect(ui.el.querySelector('.payments__item .payment-panel')).toBeNull();
    await ui.click('.payment-panel__close');
    expect(ui.el.querySelector('.payment-panel')).toBeNull();
  });

  it('Given_AnOpenDetail_When_TheFilterOrThePageChanges_Then_ItIsClosed', async () => {
    api.on(listEstablishmentPayments, () => ({ items: listed, page: 1, pageSize: 20, totalCount: 41 }));
    await openDetail();
    await ui.click('.payments__next');
    expect(ui.el.querySelector('.payment-panel')).toBeNull();

    await ui.click('.payments__open');
    await ui.submit('.payments__filters');
    expect(ui.el.querySelector('.payment-panel')).toBeNull();
  });

  it('Given_AnotherEstablishment_When_Chosen_Then_TheListIsReadAgainAndThePanelClosed', async () => {
    await openDetail();

    TestBed.inject(ActiveEstablishmentService).set('22222222-2222-4222-8222-222222222222');
    await ui.settle();

    expect(ui.el.querySelector('.payment-panel')).toBeNull();
    expect(api.paramsOf(listEstablishmentPayments).at(-1)).toMatchObject({ 'X-Establishment-Id': '22222222-2222-4222-8222-222222222222' });
  });
});
