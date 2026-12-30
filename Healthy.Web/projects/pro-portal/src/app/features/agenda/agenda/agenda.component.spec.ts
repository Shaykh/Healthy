import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Agenda, Appointment, cancelAppointment, getAgenda, getAppointment } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { abidjanDayKey, addDays, ConfirmOptions, ConfirmService, dayStartIso } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, SHARED, T } from '../../../testing/translations';
import { agendaWindow } from '../agenda-window';
import { AgendaReferences } from '../agenda-references';
import { AgendaScope } from '../agenda-scope';
import { AgendaComponent } from './agenda.component';

const E = '11111111-1111-4111-8111-111111111111';
const TODAY = abidjanDayKey(new Date().toISOString());

interface Call {
  from: string;
  to: string;
  view: string;
  professionalIds?: string[];
  siteId?: string;
}

describe('AgendaComponent (US-041, RG-047, D9)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<AgendaComponent>;
  let ui: ScreenHarness;

  const agendaFor = (): Agenda => ({
    from: '',
    to: '',
    availability: [{ ruleId: 'r1', professionalId: 'p1', siteId: 's1', start: `${TODAY}T08:00:00Z`, end: `${TODAY}T12:00:00Z`, onlineBooking: true }],
    blocks: [{ id: 'b1', establishmentId: E, professionalId: 'p1', from: `${TODAY}T14:00:00Z`, to: `${TODAY}T15:00:00Z`, reason: 'Réunion' }],
    appointments: [{ id: 'a1', professionalId: 'p1', siteId: 's1', start: `${TODAY}T09:00:00Z`, end: `${TODAY}T09:30:00Z`, status: 'confirmed' } as Appointment],
  });

  let confirmations: ConfirmOptions[];
  let notifications: FakeNotifications;

  const open = async (roles: string[], handler: () => Agenda = agendaFor, query: Record<string, string> = {}, fake: FakeApi = new FakeApi()): Promise<void> => {
    api = fake.on(getAgenda, handler);
    confirmations = [];
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
        { provide: ConfirmService, useValue: { confirm: (o: ConfirmOptions) => confirmations.push(o) } },
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        {
          provide: AgendaScope,
          useValue: {
            canRead: signal(true),
            canManage: signal(roles.some((r) => ['practitioner', 'secretary', 'establishment_admin'].includes(r))),
            ownOnly: signal(roles.length === 1 && roles[0] === 'practitioner'),
            ownProfessionalId: signal('p1'),
            canCancel: signal(roles.some((r) => ['practitioner', 'replacement', 'secretary', 'reception'].includes(r))),
          },
        },
        {
          provide: AgendaReferences,
          useValue: {
            sites: signal([{ id: 's1', name: 'Cabinet Plateau' }, { id: 's2', name: 'Clinique Cocody' }]),
            practitioners: signal([{ id: 'p1', name: 'Dr Awa' }, { id: 'p2', name: 'Dr Koffi' }]),
            siteNames: signal({ s1: 'Cabinet Plateau', s2: 'Clinique Cocody' }),
            practitionerNames: signal({ p1: 'Dr Awa', p2: 'Dr Koffi' }),
            available: signal(true),
            load: () => Promise.resolve(),
          },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(E);
    fixture = TestBed.createComponent(AgendaComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  const calls = (): Call[] => api.paramsOf(getAgenda) as Call[];
  const last = (): Call => calls()[calls().length - 1];

  it('Given_TheDefaultView_When_Opened_Then_TheWeekOfTodayIsRequestedAndSevenColumnsShown', async () => {
    await open(['secretary']);

    const w = agendaWindow('week', TODAY);
    expect(last().view).toBe('week');
    expect(last().from).toBe(dayStartIso(w.from));
    expect(last().to).toBe(dayStartIso(addDays(w.from, 7)));
    expect(ui.el.querySelectorAll('.agenda__column')).toHaveLength(7);
  });

  // ANO-15-015 : les boutons de vue (bascule) se distinguent des boutons de navigation dans le temps.
  it('Given_TheToolbar_When_Shown_Then_ViewButtonsFormASegmentedGroupDistinctFromTheTextNavigationButtons', async () => {
    await open(['secretary']);

    const views = ui.el.querySelector('.agenda__views');
    expect(views?.classList).toContain('agenda__segmented');
    const viewButtons = Array.from(views?.querySelectorAll('button') ?? []);
    expect(viewButtons).toHaveLength(3);
    expect(viewButtons.filter((b) => b.getAttribute('aria-pressed') === 'true')).toHaveLength(1);

    const nav = ui.el.querySelector('.agenda__nav');
    expect(nav?.getAttribute('role')).toBe('group');
    expect(nav?.getAttribute('aria-label')).toBe(T.agenda.nav.label);
    const navButtons = Array.from(nav?.querySelectorAll('button') ?? []);
    expect(navButtons).toHaveLength(3);
    for (const button of navButtons) {
      expect(button.classList).not.toContain('mat-mdc-outlined-button');
      expect(button.hasAttribute('aria-pressed')).toBe(false);
    }
    expect(ui.el.querySelector('.agenda__previous')?.textContent).toContain('‹');
    expect(ui.el.querySelector('.agenda__next')?.textContent).toContain('›');
  });

  it('Given_TheDayView_When_Chosen_Then_OneDayIsRequestedWithAvailabilityBlocksAndAppointments', async () => {
    await open(['secretary']);

    await ui.click('.agenda__view-day');

    expect(last().view).toBe('day');
    expect(Date.parse(last().to) - Date.parse(last().from)).toBe(86_400_000);
    expect(ui.el.querySelector('.agenda-day__entry--availability')).not.toBeNull();
    expect(ui.el.querySelector('.agenda-day__entry--block')?.getAttribute('data-style')).toBe('dashed');
    expect(ui.text('.agenda-day__entry--appointment')).toContain(SHARED.ui.appointmentStatus.confirmed);
  });

  it('Given_TheMonthView_When_Chosen_Then_FortyTwoDaysAreRequestedAndAGridOfCountsShown', async () => {
    await open(['secretary']);

    await ui.click('.agenda__view-month');

    expect(last().view).toBe('month');
    expect(Date.parse(last().to) - Date.parse(last().from)).toBe(42 * 86_400_000);
    expect(ui.el.querySelectorAll('.agenda__cell')).toHaveLength(42);
    expect(ui.text('.agenda__cell--today')).toContain('1');
  });

  it('Given_AMonthCell_When_Clicked_Then_TheDayViewOfThatDayOpens', async () => {
    await open(['secretary']);
    await ui.click('.agenda__view-month');

    await ui.click('.agenda__cell--today');

    expect(last().view).toBe('day');
    expect(last().from).toBe(dayStartIso(TODAY));
  });

  it('Given_TheWeekView_When_NextAndPreviousAreUsed_Then_TheWindowMovesBySevenDays', async () => {
    await open(['secretary']);
    const first = last().from;

    await ui.click('.agenda__next');
    expect(Date.parse(last().from) - Date.parse(first)).toBe(7 * 86_400_000);
    await ui.click('.agenda__previous');
    expect(last().from).toBe(first);
    await ui.click('.agenda__next');
    await ui.click('.agenda__today');
    expect(last().from).toBe(first);
  });

  it('Given_APractitioner_When_Opened_Then_OnlyHisOwnAgendaIsRequestedWithoutAPractitionerChoice', async () => {
    await open(['practitioner']);

    expect(last().professionalIds).toEqual(['p1']);
    expect(ui.el.querySelector('select.agenda__practitioner')).toBeNull();
  });

  it('Given_ASecretary_When_ThePractitionerIsChosen_Then_TheAgendaIsFilteredOnHim', async () => {
    await open(['secretary']);
    expect(last().professionalIds).toBeUndefined();

    await ui.fill('select.agenda__practitioner', 'p2', 'change');

    expect(last().professionalIds).toEqual(['p2']);
  });

  it('Given_ASiteFilter_When_Chosen_Then_TheSiteIsSentToTheServer', async () => {
    await open(['secretary']);

    await ui.fill('select.agenda__site', 's2', 'change');

    expect(last().siteId).toBe('s2');
  });

  it('Given_Reception_When_Opened_Then_ReadOnlyWithoutTheManagementLink', async () => {
    await open(['reception']);

    expect(ui.el.querySelector('.agenda__manage')).toBeNull();
    expect(ui.el.querySelector('.agenda__column')).not.toBeNull();
  });

  it('Given_ASecretary_When_Opened_Then_TheLinkToAvailabilitiesIsOffered', async () => {
    await open(['secretary']);

    expect(ui.el.querySelector('a.agenda__manage')?.getAttribute('href')).toBe('/agenda/availability');
  });

  it('Given_AForbiddenColleagueAgenda_When_Opened_Then_ATranslatedMessageIsShown', async () => {
    await open(['secretary'], () => {
      throw problem(403, 'appointment.agenda_not_allowed');
    });

    expect(ui.text('.agenda__error')).toContain(ERR.appointment.agenda_not_allowed);
  });

  it('Given_AnEmptyWeek_When_Opened_Then_EachDayShowsTheEmptyMessage', async () => {
    await open(['secretary'], () => ({ from: '', to: '', availability: [], blocks: [], appointments: [] }));

    expect(ui.el.querySelectorAll('.agenda-day__empty')).toHaveLength(7);
  });

  it('Given_NoActiveEstablishment_When_Opened_Then_NothingIsRequested', async () => {
    await open(['secretary']);
    const before = calls().length;

    TestBed.inject(ActiveEstablishmentService).set(null);
    await ui.settle();

    expect(calls()).toHaveLength(before);
    expect(ui.el.querySelector('.agenda__column')).toBeNull();
  });

  it('Given_AnErrorAndTheMonthView_When_Rendered_Then_NoCellShowsACount', async () => {
    await open(['secretary'], () => {
      throw problem(403, 'appointment.agenda_not_allowed');
    });

    await ui.click('.agenda__view-month');

    expect(ui.el.querySelector('.agenda__cell-count')).toBeNull();
  });

  it('Given_AMonthWithBlocksAndAppointments_When_Rendered_Then_TheTodayCellShowsTheirCounts', async () => {
    await open(['secretary'], () => ({
      ...agendaFor(),
      appointments: [...agendaFor().appointments, { id: 'a-no-start', status: 'pending' } as Appointment],
    }));

    await ui.click('.agenda__view-month');

    const today = ui.text('.agenda__cell--today');
    expect(today).toContain('1 slot');
    expect(today).toContain('1 block');
    expect(today).toContain('1 appointment');
  });

  it('Given_TheMonthView_When_NavigatedForwardAndBack_Then_CellsOutsideTheMonthAreMarked', async () => {
    await open(['secretary']);
    await ui.click('.agenda__view-month');

    await ui.click('.agenda__next');

    expect(ui.el.querySelectorAll('.agenda__cell--outside').length).toBeGreaterThan(0);
  });
  describe('rendez-vous (itération 16, D9)', () => {
    const later = new Date(Math.floor(Date.now() / 1000) * 1000 + 48 * 3_600_000).toISOString();
    const DEEP = { date: abidjanDayKey(later), appointment: 'a9' };
    const booked = (over: Partial<Appointment> = {}): Appointment => ({
      id: 'a9', establishmentId: 'e1', code: 'RV-7K2', status: 'confirmed', professionalId: 'p1', siteId: 's1', actLabel: 'Consultation', patientId: 'secret-patient', start: later, end: later, ...over,
    });
    const withAppointments = (...appointments: Appointment[]) => (): Agenda => ({ from: '', to: '', availability: [], blocks: [], appointments });
    const deep = (roles: string[], over: Partial<Appointment> = {}, fake = new FakeApi().on(cancelAppointment, () => booked({ status: 'cancelled' }))): Promise<void> =>
      open(roles, withAppointments(booked(over)), DEEP, fake);

    it.each(['day', 'week'])('Given_An%sView_When_AnAppointmentIsOpened_Then_ItsCardShowsStatusActPlaceAndCodeWithoutPatientName', async (view) => {
      await open(['secretary']);
      if (view === 'day') {
        await ui.click('.agenda__view-day');
      }

      await ui.click('.agenda-day__open');

      const panel = ui.text('hy-appointment-panel');
      expect(panel).toContain(SHARED.ui.appointmentStatus.confirmed);
      expect(panel).toContain(SHARED.ui.agendaDay.patient);
      expect(panel).toContain('Dr Awa');
      expect(panel).toContain('Cabinet Plateau');
      await ui.click('.appointment-panel__close');
      expect(ui.el.querySelector('hy-appointment-panel')).toBeNull();
    });

    it('Given_ADeepLink_When_Opened_Then_TheDayViewShowsThatAppointment', async () => {
      await deep(['secretary']);

      expect(last().view).toBe('day');
      expect(last().from).toBe(dayStartIso(abidjanDayKey(later)));
      expect(ui.text('hy-appointment-panel')).toContain('RV-7K2');
      expect(ui.text('hy-appointment-panel')).toContain('Consultation');
      expect(ui.el.textContent).not.toContain('secret-patient');
    });

    it('Given_AnUpcomingAppointment_When_CancelledWithAReasonAndConfirmed_Then_SentAndTheAgendaReloaded', async () => {
      await deep(['reception']);

      const reason = ui.el.querySelector('.appointment-panel__reason') as HTMLTextAreaElement;
      expect(reason.maxLength).toBe(500);
      expect(ui.text('.appointment-panel__hint')).toContain(T.agenda.appointment.reasonHint);
      await ui.fill('.appointment-panel__reason', '  Praticien absent ');
      await ui.click('.appointment-panel__cancel');
      expect(api.paramsOf(cancelAppointment)).toEqual([]);
      const before = calls().length;
      confirmations[0].accept();
      await ui.settle();

      expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'a9', body: { reason: 'Praticien absent' } }]);
      expect(calls().length).toBe(before + 1);
      expect(notifications.summaries('success')).toEqual([T.agenda.appointment.cancelled]);
      expect(ui.el.querySelector('hy-appointment-panel')).toBeNull();
    });

    it('Given_NoReason_When_Cancelled_Then_AnEmptyBodyIsSent', async () => {
      await deep(['practitioner']);

      await ui.click('.appointment-panel__cancel');
      confirmations[0].accept();
      await ui.settle();

      expect(api.paramsOf(cancelAppointment)).toEqual([{ appointmentId: 'a9', body: {} }]);
    });

    it('Given_ARefusal_When_Cancelled_Then_TheTranslatedMessageStaysAndTheAgendaIsReadAgain', async () => {
      await deep(['secretary'], {}, new FakeApi().on(cancelAppointment, () => {
        throw problem(409, 'appointment.invalid_transition');
      }));
      const before = calls().length;

      await ui.click('.appointment-panel__cancel');
      confirmations[0].accept();
      await ui.settle();

      expect(ui.text('.appointment-panel__error')).toContain(ERR.appointment.invalid_transition);
      expect(calls().length).toBe(before + 1);
    });

    const cancelledWith = (reason: string | null): FakeApi => new FakeApi().on(getAppointment, () => booked({ status: 'cancelled', cancellationReason: reason }));

    it('Given_ACancelledAppointment_When_Opened_Then_ItsReasonIsReadFromTheDetailAndShownAsPlainText', async () => {
      await deep(['secretary'], { status: 'cancelled' }, cancelledWith('<b>Voyage</b>'));

      expect(api.paramsOf(getAppointment)).toEqual([{ appointmentId: 'a9' }]);
      expect(ui.text('.appointment-panel__cancellation-reason')).toContain(T.agenda.appointment.cancellationReason);
      expect(ui.text('.appointment-panel__cancellation-reason')).toContain('<b>Voyage</b>');
      expect(ui.el.querySelector('.appointment-panel__cancellation-reason b')).toBeNull();
      expect(ui.text('.agenda-day__entry--appointment')).not.toContain('Voyage');
    });

    it('Given_ACancelledAppointmentWithoutReason_When_Opened_Then_NoReasonBlock', async () => {
      await deep(['secretary'], { status: 'cancelled' }, cancelledWith(null));

      expect(ui.el.querySelector('.appointment-panel__cancellation-reason')).toBeNull();
      expect(ui.el.querySelector('.appointment-panel__error')).toBeNull();
    });

    it('Given_ACancelledAppointmentWhoseDetailFails_When_Opened_Then_TheErrorIsShown', async () => {
      await deep(['secretary'], { status: 'cancelled' }, new FakeApi().on(getAppointment, () => {
        throw problem(404, 'appointment.not_found');
      }));

      expect(ui.text('.appointment-panel__error')).toContain(ERR.appointment.not_found);
    });

    it.each([
      ['an answer', (): unknown => booked({ status: 'cancelled', cancellationReason: 'Tardif' })],
      ['a failure', (): unknown => { throw problem(503, 'gateway.upstream_unavailable'); }],
    ])('Given_APanelClosedBeforeTheDetail_When_ItArrives_Then_ItIsIgnored (%s)', async (_label, answer) => {
      let release = (): void => undefined;
      const pending = new Promise<void>((resolve) => (release = resolve));
      await deep(['secretary'], { status: 'cancelled' }, new FakeApi().on(getAppointment, () => pending.then(answer)));

      await ui.click('.appointment-panel__close');
      release();
      await ui.settle();

      expect(ui.el.querySelector('hy-appointment-panel')).toBeNull();
      expect(ui.el.querySelector('.agenda__error')).toBeNull();
    });

    it('Given_AConfirmedAppointment_When_Opened_Then_TheDetailIsNotRead', async () => {
      await deep(['secretary']);

      expect(api.paramsOf(getAppointment)).toEqual([]);
    });

    // CT-17-001 et CT-17-011 : statut « En attente de paiement », annulable par l'établissement.
    it('Given_AnAppointmentAwaitingPayment_When_Shown_Then_ItSaysSoAndCanBeCancelled', async () => {
      await deep(['secretary'], { status: 'pending_payment' });

      expect(ui.text('hy-appointment-panel')).toContain(SHARED.ui.appointmentStatus.pending_payment);
      expect(ui.text('app-ui-agenda-day')).toContain(SHARED.ui.appointmentStatus.pending_payment);
      expect(ui.el.querySelector('.appointment-panel__cancel')).not.toBeNull();
    });

    it.each([
      ['an administrator', ['establishment_admin'], {}],
      ['a cancelled appointment', ['secretary'], { status: 'cancelled' as const }],
      ['a past appointment', ['secretary'], { start: '2020-01-01T08:00:00Z' }],
    ])('Given_NoRightToCancel_When_Shown_Then_NoCancelAction (%s)', async (_label, roles, over) => {
      // Un rendez-vous passé se lit sur son propre jour.
      const start = (over as Appointment).start ?? later;
      await open(roles, withAppointments(booked({ ...over, start, end: start })), { date: abidjanDayKey(start), appointment: 'a9' });

      expect(ui.el.querySelector('hy-appointment-panel')).not.toBeNull();
      expect(ui.el.querySelector('.appointment-panel__cancel')).toBeNull();
    });

    it('Given_ALinkToAnAppointmentGoneFromTheAgenda_When_Opened_Then_AMessageSaysSo', async () => {
      await open(['secretary'], withAppointments(), DEEP);

      expect(ui.text('.agenda__missing')).toContain(T.agenda.appointment.notFound);
      expect(ui.el.querySelector('hy-appointment-panel')).toBeNull();
    });

    it.each([
      ['a date alone', { date: abidjanDayKey(later) }, 'day'],
      ['an unreadable date', { date: 'demain', appointment: 'a9' }, 'week'],
    ])('Given_AnIncompleteLink_When_Opened_Then_NothingIsSelected (%s)', async (_label, query, view) => {
      await open(['secretary'], withAppointments(booked()), query as Record<string, string>);

      expect(last().view).toBe(view);
      expect(ui.el.querySelector('hy-appointment-panel')).toBeNull();
      expect(ui.el.querySelector('.agenda__missing')).toBeNull();
    });

    it('Given_TheMonthView_When_Shown_Then_EachStatusHasAnIconAndAWord', async () => {
      await open(['secretary'], () => ({
        ...agendaFor(),
        appointments: [...agendaFor().appointments, { id: 'a2', status: 'cancelled', start: `${TODAY}T10:00:00Z` } as Appointment, { id: 'a3', status: 'confirmed', start: `${TODAY}T11:00:00Z` } as Appointment],
      }));

      await ui.click('.agenda__view-month');

      const statuses = Array.from(ui.el.querySelectorAll('.agenda__cell--today .agenda__cell-status'));
      expect(statuses.map((e) => e.querySelector('mat-icon')?.textContent?.trim())).toEqual(['check_circle', 'cancel']);
      expect(statuses[0].textContent).toContain('2');
      expect(statuses[0].textContent).toContain(SHARED.ui.appointmentStatus.confirmed);
      expect(statuses[1].textContent).toContain(SHARED.ui.appointmentStatus.cancelled);
    });
  });

});
