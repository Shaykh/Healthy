import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Slot } from '@healthy/shared/api';

import fr from '../i18n/assets/fr.json';
import en from '../i18n/assets/en.json';
import { provideTestTransloco } from '../i18n/transloco-testing';
import { SlotPickerComponent } from './slot-picker.component';

const slot = (id: string, start: string, end: string): Slot => ({ id, actId: 'a1', professionalId: 'p1', siteId: 's1', start, end, state: 'free' });

const SLOTS: Slot[] = [
  slot('1', '2026-12-23T08:00:00Z', '2026-12-23T08:30:00Z'),
  slot('2', '2026-12-23T08:30:00Z', '2026-12-23T09:00:00Z'),
  slot('3', '2026-12-25T10:00:00Z', '2026-12-25T10:30:00Z'),
];

describe('SlotPickerComponent (US-030, D10)', () => {
  const render = async (inputs: Record<string, unknown>, lang: 'fr' | 'en' = 'en') => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ fr, en }, lang)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load(lang));
    const fixture = TestBed.createComponent(SlotPickerComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  };

  const days = (el: HTMLElement) => Array.from(el.querySelectorAll<HTMLButtonElement>('.slot-picker__day'));
  const times = (el: HTMLElement) => Array.from(el.querySelectorAll<HTMLButtonElement>('.slot-picker__slot')).map((b) => b.textContent?.trim());

  it('Given_SevenDaysAndSlots_When_Rendered_Then_OneButtonPerDayAndFirstDayWithSlotsIsOpen', async () => {
    const { el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 });

    expect(days(el)).toHaveLength(7);
    expect(days(el).filter((d) => d.disabled)).toHaveLength(5);
    expect(times(el)).toEqual(['08:00', '08:30']);
    expect(days(el)[1].getAttribute('aria-pressed')).toBe('true');
  });

  it('Given_ReducedData_When_ThreeDaysAreRequested_Then_OnlyThreeDaysAreShown', async () => {
    const { el } = await render({ slots: SLOTS.slice(0, 2), from: '2026-12-23', days: 3 });

    expect(days(el)).toHaveLength(3);
  });

  it('Given_ADayButton_When_Clicked_Then_ItsSlotsAreListed', async () => {
    const { fixture, el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 });

    days(el)[3].click();
    fixture.detectChanges();

    expect(times(el)).toEqual(['10:00']);
  });

  it('Given_ASlot_When_Clicked_Then_TheSlotIsEmittedAndMarkedSelected', async () => {
    const { fixture, el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 });
    const emitted: Slot[] = [];
    fixture.componentInstance.slotSelected.subscribe((s: Slot) => emitted.push(s));

    el.querySelectorAll<HTMLButtonElement>('.slot-picker__slot')[1].click();
    fixture.detectChanges();

    expect(emitted.map((s) => s.id)).toEqual(['2']);
    expect(el.querySelectorAll('.slot-picker__slot')[1].getAttribute('aria-pressed')).toBe('true');
  });

  it('Given_NoSlot_When_Rendered_Then_AnEmptyMessageIsShownAndNoTimeButton', async () => {
    const { el } = await render({ slots: [], from: '2026-12-22', days: 7 });

    expect(el.querySelector('.slot-picker__empty')?.textContent).toContain(en.ui.slotPicker.empty);
    expect(times(el)).toEqual([]);
  });

  it('Given_Loading_When_Rendered_Then_AStatusMessageReplacesTheDays', async () => {
    const { el } = await render({ slots: [], from: '2026-12-22', days: 7, loading: true });

    expect(el.querySelector('[role="status"]')?.textContent).toContain(en.ui.slotPicker.loading);
    expect(days(el)).toHaveLength(0);
  });

  it('Given_FrenchLanguage_When_Rendered_Then_DayLabelsAreFrench', async () => {
    const { el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 }, 'fr');

    expect(days(el)[1].textContent?.toLowerCase()).toContain('mer');
  });

  it('Given_NewSlotsOnTheSameDay_When_Refreshed_Then_TheOpenDayIsKept', async () => {
    const { fixture, el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 });
    days(el)[3].click();
    fixture.detectChanges();

    fixture.componentRef.setInput('slots', [...SLOTS]);
    fixture.detectChanges();

    expect(times(el)).toEqual(['10:00']);
  });

  it('Given_TheOpenDayLosesItsSlots_When_Refreshed_Then_TheNextDayWithSlotsOpens', async () => {
    const { fixture, el } = await render({ slots: SLOTS, from: '2026-12-22', days: 7 });
    days(el)[3].click();
    fixture.detectChanges();

    fixture.componentRef.setInput('slots', SLOTS.slice(0, 2));
    fixture.detectChanges();

    expect(times(el)).toEqual(['08:00', '08:30']);
  });

  it('Given_ASlotWithoutIdentifier_When_Clicked_Then_ItIsStillEmitted', async () => {
    const { fixture, el } = await render({ slots: [{ start: '2026-12-23T08:00:00Z', end: '2026-12-23T08:30:00Z' }], from: '2026-12-22', days: 7 });
    const emitted: Slot[] = [];
    fixture.componentInstance.slotSelected.subscribe((s: Slot) => emitted.push(s));

    el.querySelector<HTMLButtonElement>('.slot-picker__slot')?.click();

    expect(emitted).toHaveLength(1);
  });
});
