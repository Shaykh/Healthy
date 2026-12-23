import { agendaWindow, mondayOf, shiftAnchor } from './agenda-window';

describe('agenda-window (US-041, D7)', () => {
  it('Given_AWednesday_When_MondayIsComputed_Then_TheWeekStartsOnMonday', () => {
    expect(mondayOf('2026-12-23')).toBe('2026-12-21');
    expect(mondayOf('2026-12-21')).toBe('2026-12-21');
    expect(mondayOf('2026-12-27')).toBe('2026-12-21');
  });

  it('Given_EachView_When_WindowIsComputed_Then_DayWeekAndMonthHaveTheExpectedBounds', () => {
    expect(agendaWindow('day', '2026-12-23')).toEqual({ from: '2026-12-23', days: 1 });
    expect(agendaWindow('week', '2026-12-23')).toEqual({ from: '2026-12-21', days: 7 });
    // Décembre 2026 commence un mardi : la grille de 6 semaines débute le lundi 30 novembre.
    expect(agendaWindow('month', '2026-12-23')).toEqual({ from: '2026-11-30', days: 42 });
  });

  it('Given_TheMonthView_When_WindowIsComputed_Then_ItNeverExceedsTheFortyTwoDaysOfTheContract', () => {
    for (const anchor of ['2026-02-10', '2026-03-01', '2026-08-31', '2027-01-01']) {
      expect(agendaWindow('month', anchor).days).toBeLessThanOrEqual(42);
    }
  });

  it('Given_AView_When_TheAnchorIsShifted_Then_ItMovesByOneDayWeekOrMonth', () => {
    expect(shiftAnchor('day', '2026-12-31', 1)).toBe('2027-01-01');
    expect(shiftAnchor('week', '2026-12-23', -1)).toBe('2026-12-16');
    expect(shiftAnchor('month', '2026-12-23', 1)).toBe('2027-01-23');
    expect(shiftAnchor('month', '2026-01-31', 1)).toBe('2026-02-28');
  });
});
