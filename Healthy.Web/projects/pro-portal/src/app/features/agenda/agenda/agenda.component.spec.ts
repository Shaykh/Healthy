import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Agenda, getAgenda } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { abidjanDayKey, addDays, dayStartIso } from '@healthy/shared/ui';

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
    appointments: [{ id: 'a1', professionalId: 'p1', siteId: 's1', start: `${TODAY}T09:00:00Z`, end: `${TODAY}T09:30:00Z`, status: 'confirmed' }],
  });

  const open = async (roles: string[], handler: () => Agenda = agendaFor): Promise<void> => {
    api = new FakeApi().on(getAgenda, handler);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(new FakeNotifications()),
        {
          provide: AgendaScope,
          useValue: {
            canRead: signal(true),
            canManage: signal(roles.some((r) => ['practitioner', 'secretary', 'establishment_admin'].includes(r))),
            ownOnly: signal(roles.length === 1 && roles[0] === 'practitioner'),
            ownProfessionalId: signal('p1'),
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
      appointments: [...agendaFor().appointments, { id: 'a-no-start', status: 'pending' }],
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
});
