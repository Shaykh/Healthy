import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AgendaAvailability, Appointment, Block } from '@healthy/shared/api';

import en from '../i18n/assets/en.json';
import fr from '../i18n/assets/fr.json';
import { provideTestTransloco } from '../i18n/transloco-testing';
import { AgendaDayComponent } from './agenda-day.component';

const AVAILABILITY: AgendaAvailability[] = [
  { ruleId: 'r2', professionalId: 'p1', siteId: 's1', start: '2026-12-23T14:00:00Z', end: '2026-12-23T17:00:00Z', onlineBooking: false },
  { ruleId: 'r1', professionalId: 'p1', siteId: 's1', start: '2026-12-23T08:00:00Z', end: '2026-12-23T12:00:00Z', onlineBooking: true },
  { ruleId: 'r3', professionalId: 'p1', siteId: 's1', start: '2026-12-24T08:00:00Z', end: '2026-12-24T12:00:00Z', onlineBooking: true },
];
const BLOCKS: Block[] = [
  { id: 'b1', establishmentId: 'e1', professionalId: 'p1', from: '2026-12-23T09:00:00Z', to: '2026-12-23T10:00:00Z', reason: 'Formation' },
  { id: 'b2', establishmentId: 'e1', professionalId: 'p1', from: '2026-12-22T22:00:00Z', to: '2026-12-23T01:00:00Z' },
];
const APPOINTMENTS: Appointment[] = [
  { id: 'a1', professionalId: 'p1', siteId: 's1', start: '2026-12-23T11:00:00Z', end: '2026-12-23T11:30:00Z', status: 'confirmed', code: 'RV-1' } as Appointment,
  { id: 'a2', professionalId: 'p1', siteId: 's1', start: '2026-12-23T11:30:00Z', end: '2026-12-23T12:00:00Z', status: 'no_show' } as Appointment,
];

describe('AgendaDayComponent (US-041, D9)', () => {
  const render = async (inputs: Record<string, unknown>, lang: 'fr' | 'en' = 'en') => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ fr, en }, lang)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load(lang));
    const fixture = TestBed.createComponent(AgendaDayComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };
  const entries = (el: HTMLElement) => Array.from(el.querySelectorAll('.agenda-day__entry'));

  it('Given_ADay_When_Rendered_Then_OnlyThatDaysEntriesAreShownInChronologicalOrder', async () => {
    const el = await render({ day: '2026-12-23', availability: AVAILABILITY, blocks: BLOCKS, appointments: APPOINTMENTS });

    const kinds = entries(el).map((e) => e.className.match(/agenda-day__entry--(\w+)/)?.[1]);
    // Blocage de la veille (déborde sur le jour), plage du matin, blocage, deux rendez-vous, plage de l'après-midi.
    expect(kinds).toEqual(['block', 'availability', 'block', 'appointment', 'appointment', 'availability']);
  });

  it('Given_ABlock_When_Rendered_Then_ItIsMarkedAsDashedWithAWord', async () => {
    const el = await render({ day: '2026-12-23', availability: [], blocks: BLOCKS.slice(0, 1), appointments: [] });

    const block = el.querySelector('.agenda-day__entry--block') as HTMLElement;
    expect(block.getAttribute('data-style')).toBe('dashed');
    expect(block.textContent).toContain(en.ui.agendaDay.block);
    expect(block.textContent).toContain('Formation');
    expect(block.textContent).toContain('09:00');
  });

  it('Given_OnlineAndOfflineAvailability_When_Rendered_Then_EachCarriesAWord', async () => {
    const el = await render({ day: '2026-12-23', availability: AVAILABILITY, blocks: [], appointments: [] });

    const texts = Array.from(el.querySelectorAll('.agenda-day__entry--availability')).map((e) => e.textContent);
    expect(texts[0]).toContain(en.ui.agendaDay.online);
    expect(texts[1]).toContain(en.ui.agendaDay.offline);
  });

  it('Given_AppointmentStatuses_When_Rendered_Then_EachShowsAnIconAndAWordNotOnlyAColour', async () => {
    const el = await render({ day: '2026-12-23', availability: [], blocks: [], appointments: APPOINTMENTS });

    const rows = Array.from(el.querySelectorAll('.agenda-day__entry--appointment'));
    expect(rows[0].textContent).toContain(en.ui.appointmentStatus.confirmed);
    expect(rows[0].querySelector('mat-icon')?.textContent?.trim()).toBe('check_circle');
    expect(rows[1].textContent).toContain(en.ui.appointmentStatus.no_show);
    expect(rows[1].querySelector('mat-icon')?.textContent?.trim()).toBe('person_off');
    expect(rows[1].getAttribute('data-severity')).toBe('danger');
  });

  it('Given_SiteAndPractitionerNames_When_Rendered_Then_TheyReplaceIdentifiers', async () => {
    const el = await render({
      day: '2026-12-23',
      availability: AVAILABILITY.slice(1, 2),
      blocks: [],
      appointments: [],
      siteNames: { s1: 'Cabinet Plateau' },
      practitionerNames: { p1: 'Dr Awa' },
      showPractitioner: true,
    });

    expect(el.textContent).toContain('Cabinet Plateau');
    expect(el.textContent).toContain('Dr Awa');
    expect(el.textContent).not.toContain('s1');
  });

  it('Given_NothingThatDay_When_Rendered_Then_AnEmptyMessageIsShown', async () => {
    const el = await render({ day: '2026-12-25', availability: AVAILABILITY, blocks: BLOCKS, appointments: APPOINTMENTS });

    expect(entries(el)).toHaveLength(0);
    expect(el.querySelector('.agenda-day__empty')?.textContent).toContain(en.ui.agendaDay.empty);
  });

  it('Given_FrenchLanguage_When_Rendered_Then_WordsAreFrench', async () => {
    const el = await render({ day: '2026-12-23', availability: [], blocks: BLOCKS.slice(0, 1), appointments: APPOINTMENTS.slice(0, 1) }, 'fr');

    expect(el.textContent).toContain(fr.ui.agendaDay.block);
    expect(el.textContent).toContain(fr.ui.appointmentStatus.confirmed);
  });

  it('Given_AnAvailabilityAndABlockStartingTogether_When_Rendered_Then_TheOrderIsStable', async () => {
    const el = await render({
      day: '2026-12-23',
      availability: [AVAILABILITY[1]],
      blocks: [{ id: 'b3', establishmentId: 'e1', professionalId: 'p1', from: '2026-12-23T08:00:00Z', to: '2026-12-23T09:00:00Z' }],
      appointments: [],
    });

    const kinds = entries(el).map((e) => e.className.match(/agenda-day__entry--(\w+)/)?.[1]);
    expect(kinds).toEqual(['availability', 'block']);
  });

  it('Given_AnAppointmentWithoutStatus_When_Rendered_Then_AGenericIconAndThePendingWordAreShown', async () => {
    const el = await render({
      day: '2026-12-23',
      availability: [],
      blocks: [],
      appointments: [{ id: 'a9', start: '2026-12-23T10:00:00Z', end: '2026-12-23T10:30:00Z' } as Appointment],
    });

    const row = el.querySelector('.agenda-day__entry--appointment') as HTMLElement;
    expect(row.querySelector('mat-icon')?.textContent?.trim()).toBe('event');
    expect(row.textContent).toContain(en.ui.appointmentStatus.pending);
  });
});

describe('AgendaDayComponent : rendez-vous de la plateforme (D9, itération 16)', () => {
  const APPOINTMENT: Appointment = {
    id: 'a9', establishmentId: 'e1', patientId: 'pt1', professionalId: 'p1', siteId: 's1', start: '2026-12-23T09:00:00Z', end: '2026-12-23T09:30:00Z', status: 'confirmed', code: 'RV-9', actLabel: 'Consultation',
  };
  const render = async (inputs: Record<string, unknown>) => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en }, 'en')] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(AgendaDayComponent);
    for (const [name, value] of Object.entries({ day: '2026-12-23', availability: [], blocks: [], appointments: [APPOINTMENT], ...inputs })) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    return fixture;
  };

  it('Given_AnAppointment_When_Rendered_Then_ActPatientWordAndCodeAreShownWithoutName', async () => {
    const el = (await render({})).nativeElement as HTMLElement;

    const entry = el.querySelector('.agenda-day__entry--appointment') as HTMLElement;
    expect(entry.textContent).toContain('Consultation');
    expect(entry.textContent).toContain('Patient');
    expect(entry.textContent).toContain('RV-9');
    expect(entry.textContent).toContain(en.ui.appointmentStatus.confirmed);
  });

  it('Given_ANonSelectableDay_When_Rendered_Then_NoDetailButton', async () => {
    const el = (await render({})).nativeElement as HTMLElement;

    expect(el.querySelector('.agenda-day__open')).toBeNull();
  });

  it('Given_ASelectableDay_When_TheDetailIsActivated_Then_TheAppointmentIsEmitted', async () => {
    const fixture = await render({ selectable: true });
    const emitted: Appointment[] = [];
    fixture.componentInstance.appointmentSelected.subscribe((a: Appointment) => emitted.push(a));

    const button = (fixture.nativeElement as HTMLElement).querySelector('.agenda-day__open') as HTMLButtonElement;
    expect(button.getAttribute('aria-label')).toContain('RV-9');
    expect(button.getAttribute('aria-label')).toContain('09:00');
    button.click();

    expect(emitted).toEqual([APPOINTMENT]);
  });
});
