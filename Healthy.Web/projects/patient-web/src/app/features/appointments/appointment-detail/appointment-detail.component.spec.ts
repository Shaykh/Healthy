import {
  cancelAppointment,
  getAppointment,
  getProfessionalPublicProfile,
  listAvailableSlots,
  rescheduleAppointment,
} from '@healthy/shared/api';
import { abidjanDateLong, abidjanDayKey, addDays, dayStartIso } from '@healthy/shared/ui';

import { appointment, inHours, openScreen, patientApi, PROFILE, Screen, slot } from '../../../testing/appointments';
import { FakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ERR, T } from '../../../testing/translations';
import { DIRECTORY_CONFIG } from '../../directory/directory-config';
import { AppointmentDetailComponent } from './appointment-detail.component';

const ROUTES = [{ path: 'rendez-vous/:id', component: AppointmentDetailComponent }];
const TOMORROW = addDays(abidjanDayKey(new Date().toISOString()), 1);
const FREE = `${TOMORROW}T10:00:00.000Z`;

describe('AppointmentDetailComponent (US-035, US-036, US-038)', () => {
  let api: FakeApi;

  const api0 = (over: Parameters<typeof appointment>[0] = {}): FakeApi =>
    patientApi()
      .on(getAppointment, () => appointment(over))
      .on(getProfessionalPublicProfile, () => PROFILE)
      .on(listAvailableSlots, () => [slot('s-new', FREE)])
      .on(cancelAppointment, () => appointment({ ...over, status: 'cancelled', cancelledBy: 'patient' }))
      .on(rescheduleAppointment, () => appointment({ start: FREE, end: FREE }));

  const open = async (fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/rendez-vous/r-1', [{ provide: DIRECTORY_CONFIG, useValue: { directionsUrl: '', publicBaseUrl: 'https://web.test' } }]);
  };

  afterEach(() => sessionStorage.clear());

  it('Given_AnUpcomingAppointment_When_Opened_Then_DetailFeePaymentAndActionsAreShown', async () => {
    const { ui } = await open();

    expect(ui.el.querySelector('app-ui-appointment-card')).not.toBeNull();
    expect(ui.text('.detail__fee')).toContain('15000');
    expect(ui.text('.detail__payment')).toContain(T.appointments.onSite);
    expect(ui.text('.detail__conditions')).not.toBe('');
    expect(ui.text('.detail__address')).toContain('Rue 12');
    for (const action of ['cancel', 'move', 'calendar', 'share']) {
      expect(ui.el.querySelector(`.detail__${action}`)).not.toBeNull();
    }
    expect(api.paramsOf(getAppointment)).toEqual([{ appointmentId: 'r-1' }]);
  });

  it.each([
    ['cancelled', { status: 'cancelled' as const }],
    ['past', { start: inHours(-2), end: inHours(-1) }],
  ])('Given_AClosedAppointment_When_Opened_Then_NoCancelNorMove (%s)', async (_label, over) => {
    const { ui } = await open(api0(over));

    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__move')).toBeNull();
    expect(ui.el.querySelector('.detail__calendar')).toBeNull();
  });

  it('Given_AnEstablishmentCancellation_When_Opened_Then_ItSaysWhoCancelled', async () => {
    const { ui } = await open(api0({ status: 'cancelled', cancelledBy: 'establishment' }));

    expect(ui.text('.detail__cancelled-by')).toContain(T.appointments.detail.cancelledBy.establishment);
  });

  const REASON = '<b>Voyage</b> & empêchement';

  it('Given_ACancelledAppointmentWithAReason_When_Opened_Then_TheReasonIsShownAsPlainTextAndNeverStored', async () => {
    const { ui } = await open(api0({ status: 'cancelled', cancelledBy: 'establishment', cancellationReason: REASON }));

    expect(ui.text('.detail__cancellation-reason')).toContain(T.appointments.detail.cancellationReason);
    expect(ui.text('.detail__cancellation-reason')).toContain(REASON);
    expect(ui.el.querySelector('.detail__cancellation-reason b')).toBeNull();
    expect(JSON.stringify(sessionStorage)).not.toContain('Voyage');
  });

  it.each([
    ['cancelled without a reason', { status: 'cancelled' as const, cancellationReason: null }],
    ['not cancelled', { cancellationReason: 'Ignoré' }],
  ])('Given_NoReasonToShow_When_Opened_Then_NoReasonBlock (%s)', async (_label, over) => {
    const { ui } = await open(api0(over));

    expect(ui.el.querySelector('.detail__cancellation-reason')).toBeNull();
  });

  it('Given_ACancellationWithAReason_When_Confirmed_Then_TheDetailIsReadAgainToShowIt', async () => {
    let cancelled = false;
    const { ui } = await open(
      api0()
        .on(getAppointment, () => appointment(cancelled ? { status: 'cancelled', cancellationReason: 'Empêchement' } : {}))
        .on(cancelAppointment, () => {
          cancelled = true;
          return appointment({ status: 'cancelled' });
        }),
    );

    await ui.click('.detail__cancel');
    await ui.fill('.detail__reason', 'Empêchement');
    await ui.click('.detail__confirm-cancel');

    expect(ui.text('.detail__cancellation-reason')).toContain('Empêchement');
  });

  it('Given_AFailedReadAfterCancelling_When_Confirmed_Then_TheCancellationStillShows', async () => {
    let cancelled = false;
    const { ui } = await open(
      api0()
        .on(getAppointment, () => {
          if (cancelled) {
            throw problem(503, 'gateway.upstream_unavailable');
          }
          return appointment();
        })
        .on(cancelAppointment, () => {
          cancelled = true;
          return appointment({ status: 'cancelled' });
        }),
    );

    await ui.click('.detail__cancel');
    await ui.fill('.detail__reason', 'Empêchement');
    await ui.click('.detail__confirm-cancel');

    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__error')).toBeNull();
    expect(ui.el.querySelector('.detail__action-error')).toBeNull();
  });

  it('Given_MinimalData_When_Opened_Then_NoEmptyLines', async () => {
    const { ui } = await open(
      api0({ amountXof: undefined, paymentMode: undefined, cancellableFreeUntil: undefined, professionalId: undefined }),
    );

    expect(ui.el.querySelector('.detail__fee')).toBeNull();
    expect(ui.el.querySelector('.detail__payment')).toBeNull();
    expect(ui.el.querySelector('.detail__conditions')).toBeNull();
    expect(ui.el.querySelector('.detail__share')).toBeNull();
  });

  it('Given_AnUnreadableProfile_When_Opened_Then_TheDetailStillShows', async () => {
    const { ui } = await open(
      api0().on(getProfessionalPublicProfile, () => {
        throw problem(404, 'directory.not_found');
      }),
    );

    expect(ui.el.querySelector('app-ui-appointment-card')).not.toBeNull();
    expect(ui.el.querySelector('.detail__address')).toBeNull();
  });

  it('Given_AnUnknownAppointment_When_Opened_Then_TheTranslatedMessageAndARetryAreShown', async () => {
    const { ui } = await open(
      api0().on(getAppointment, () => {
        throw problem(404, 'appointment.not_found');
      }),
    );

    expect(ui.text('.detail__error')).toContain(ERR.appointment.not_found);
    await ui.click('.detail__retry');
    expect(api.paramsOf(getAppointment)).toHaveLength(2);
  });

  it('Given_WithinTheFreeDelay_When_CancelIsOpened_Then_TheDeadlineAndNoMedicalHintAreShown', async () => {
    const { ui, notifications } = await open();

    await ui.click('.detail__cancel');

    expect(ui.text('.detail__cancel-panel')).toContain(T.appointments.detail.reasonHint);
    expect(ui.el.querySelector('.detail__late-warning')).toBeNull();
    expect((ui.el.querySelector('.detail__reason') as HTMLTextAreaElement).maxLength).toBe(500);
    await ui.fill('.detail__reason', '  Empêchement  ');
    await ui.click('.detail__confirm-cancel');

    expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'r-1', body: { reason: 'Empêchement' } }]);
    expect(notifications.summaries('success')).toContain(T.appointments.detail.cancelled);
    expect(ui.el.querySelector('.detail__cancel')).toBeNull();
    expect(ui.el.querySelector('.detail__cancel-panel')).toBeNull();
  });

  it('Given_PastTheFreeDelay_When_CancelIsOpened_Then_AWarningIsShownAndNoReasonIsSentWhenEmpty', async () => {
    const { ui } = await open(api0({ start: inHours(3), end: inHours(3.5), cancellableFreeUntil: inHours(-21) }));

    await ui.click('.detail__cancel');

    expect(ui.el.querySelector('.detail__late-warning')).not.toBeNull();
    await ui.click('.detail__confirm-cancel');
    expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'r-1', body: {} }]);
  });

  it('Given_ARefusedCancellation_When_Confirmed_Then_TheTranslatedReasonIsShownAndThePanelCanBeClosed', async () => {
    const { ui } = await open(
      api0().on(cancelAppointment, () => {
        throw problem(409, 'appointment.invalid_transition');
      }),
    );

    await ui.click('.detail__cancel');
    await ui.click('.detail__confirm-cancel');

    expect(ui.text('.detail__action-error')).toContain(ERR.appointment.invalid_transition);
    await ui.click('.detail__close-panel');
    expect(ui.el.querySelector('.detail__cancel-panel')).toBeNull();
  });

  it('Given_AMove_When_ASlotIsChosenAndConfirmed_Then_TheAppointmentIsRescheduledForTheSamePractitionerAndAct', async () => {
    const { ui, notifications } = await open();

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    expect(ui.text('.detail__new-slot')).toContain(abidjanDateLong(FREE, 'en'));
    await ui.click('.detail__confirm-move');

    const call = api.paramsOf(rescheduleAppointment)[0] as { appointmentId: string; 'Idempotency-Key': string; body: unknown };
    expect(call.appointmentId).toBe('r-1');
    expect(call['Idempotency-Key']).toBeTruthy();
    expect(call.body).toEqual({ newSlot: { professionalId: 'p-1', siteId: 's-1', actId: 'a-1', start: FREE, slotId: 's-new' } });
    expect(notifications.summaries('success')).toContain(T.appointments.detail.moved);
    expect(ui.el.querySelector('.detail__move-panel')).toBeNull();
    const slots = api.paramsOf(listAvailableSlots)[0] as { professionalId: string; actId: string; from: string; to: string };
    expect(slots.professionalId).toBe('p-1');
    expect(slots.actId).toBe('a-1');
    expect(slots.to).toBe(dayStartIso(addDays(abidjanDayKey(slots.from), 7)));
  });

  it('Given_TheTargetSlotWasTaken_When_Moving_Then_AlternativesAreOfferedAndTheInitialAppointmentStays', async () => {
    const other = `${TOMORROW}T11:00:00.000Z`;
    let attempts = 0;
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        attempts += 1;
        if (attempts === 1) {
          throw problem(409, 'appointment.slot_unavailable', undefined, { alternatives: [slot('s-alt', other)] });
        }
        return appointment({ start: other });
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.detail__taken')).toContain(ERR.appointment.slot_unavailable);
    expect(ui.text('.detail__taken')).toContain(T.appointments.detail.unchanged);
    // ANO-16-009 : encadré coloré entre le sélecteur et le bouton, avec le focus ; en haut du panneau, il restait hors de l'écran.
    const taken = ui.el.querySelector('.detail__taken') as HTMLElement;
    expect(taken.closest('.hy-notice')?.getAttribute('data-severity')).toBe('warning');
    expect(ui.el.querySelector('app-ui-slot-picker')!.compareDocumentPosition(taken) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(document.activeElement).toBe(taken);
    await ui.click('.detail__alternative');
    await ui.click('.detail__confirm-move');

    const calls = api.paramsOf(rescheduleAppointment) as { 'Idempotency-Key': string; body: { newSlot: { slotId: string } } }[];
    expect(calls[1].body.newSlot.slotId).toBe('s-alt');
    expect(calls[1]['Idempotency-Key']).not.toBe(calls[0]['Idempotency-Key']);
  });

  it('Given_ThePanelClosedWhileSlotsReload_When_TheSlotWasTaken_Then_NoMessageIsShownAfterwards', async () => {
    let release: (slots: unknown[]) => void = () => undefined;
    let reads = 0;
    const { ui } = await open(
      api0()
        .on(listAvailableSlots, () => (++reads === 1 ? [slot('s-new', FREE)] : new Promise<unknown[]>((resolve) => (release = resolve))))
        .on(rescheduleAppointment, () => {
          throw problem(409, 'appointment.slot_unavailable');
        }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');
    await ui.click('.detail__close-panel');
    release([]);
    await ui.settle();

    expect(ui.el.querySelector('.detail__taken')).toBeNull();
    expect(ui.el.querySelector('.detail__move')).not.toBeNull();
  });

  it('Given_TheMoveWindow_When_Navigated_Then_ItStaysWithinBoundsAndSlotErrorsAreRetryable', async () => {
    let fail = true;
    const { ui } = await open(
      api0().on(listAvailableSlots, () => {
        if (fail) {
          fail = false;
          throw problem(503, 'gateway.upstream_unavailable');
        }
        return [];
      }),
    );

    await ui.click('.detail__move');
    expect(ui.text('.detail__slots-error')).toContain(ERR.gateway.upstream_unavailable);
    await ui.click('.detail__slots-retry');
    expect((ui.el.querySelector('.slot-picker__previous') as HTMLButtonElement).disabled).toBe(true);
    await ui.click('.slot-picker__next');
    await ui.click('.slot-picker__previous');

    const froms = (api.paramsOf(listAvailableSlots) as { from: string }[]).map((p) => p.from);
    expect(froms).toHaveLength(4);
    expect(froms[2]).not.toBe(froms[3]);
    await ui.click('.detail__close-panel');
    expect(ui.el.querySelector('.detail__move-panel')).toBeNull();
  });

  it('Given_ARefusedMove_When_Confirmed_Then_TheTranslatedErrorIsShown', async () => {
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        throw problem(409, 'appointment.patient_overlap');
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.detail__action-error')).toContain(ERR.appointment.patient_overlap);
  });

  it('Given_AConfirmedAppointment_When_AddedToTheCalendar_Then_TheFileHasNoActNorReason', async () => {
    const blobs: Blob[] = [];
    URL.createObjectURL = vi.fn((b: Blob) => {
      blobs.push(b);
      return 'blob:x';
    });
    URL.revokeObjectURL = vi.fn();
    let name = '';
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      name = this.download;
    });
    const { ui } = await open();

    await ui.click('.detail__calendar');

    const ics = (await blobs[0].text()).replace(/\r\n /g, '');
    expect(name).toBe('rendez-vous-RV-7K2.ics');
    expect(ics).toContain(`SUMMARY:${T.appointments.calendar.title}`);
    expect(ics).toContain('DESCRIPTION:Dr Awa Kouassi');
    expect(ics).toContain('LOCATION:Cabinet Plateau\\, Rue 12');
    expect(ics).not.toContain('Consultation');
    click.mockRestore();
  });

  it('Given_AShare_When_Clicked_Then_TheProfileLinkIsCopiedNotTheAppointment', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    const { ui, notifications } = await open();

    await ui.click('.detail__share');

    expect(writeText).toHaveBeenCalledWith('https://web.test/directory/professionals/p-1');
    writeText.mockRejectedValueOnce(new Error('denied'));
    await ui.click('.detail__share');
    expect(notifications.summaries('error')).toHaveLength(1);
  });

  it('Given_NoConsent_When_Moving_Then_TheConsentsAreLinkedTheChosenSlotStaysAndARetryUsesANewKey', async () => {
    const { ui } = await open(
      api0().on(rescheduleAppointment, () => {
        throw problem(409, 'appointment.consent_required');
      }),
    );

    await ui.click('.detail__move');
    await ui.click('.slot-picker__slot');
    await ui.click('.detail__confirm-move');

    expect(ui.text('.refusal [role="alert"]')).toContain(ERR.appointment.consent_required);
    expect(ui.el.querySelector('a.refusal__consents')?.getAttribute('href')).toBe('/consents');
    expect(ui.text('.detail__new-slot')).toContain(abidjanDateLong(FREE, 'en'));
    expect(ui.el.querySelector('.detail__action-error')).toBeNull();
    await ui.click('.detail__confirm-move');

    const calls = api.paramsOf(rescheduleAppointment) as { 'Idempotency-Key': string }[];
    expect(calls).toHaveLength(2);
    expect(calls[1]['Idempotency-Key']).not.toBe(calls[0]['Idempotency-Key']);
  });
});
