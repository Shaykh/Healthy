import { abidjanDateLong, abidjanDayKey, abidjanTime, addDays, dayStartIso } from './abidjan-time';

describe('abidjan-time (RG-048)', () => {
  it('Given_AnInstant_When_DayKeyIsComputed_Then_TheAbidjanLocalDateIsReturned', () => {
    expect(abidjanDayKey('2026-12-22T23:30:00Z')).toBe('2026-12-22');
    expect(abidjanDayKey('2026-12-23T00:00:00+00:00')).toBe('2026-12-23');
    expect(abidjanDayKey('2026-12-23T01:00:00+01:00')).toBe('2026-12-23');
  });

  it('Given_AnInstant_When_TimeIsFormatted_Then_TheAbidjanHourIsShownOnTwentyFourHours', () => {
    expect(abidjanTime('2026-12-22T08:05:00Z', 'fr')).toBe('08:05');
    expect(abidjanTime('2026-12-22T15:30:00Z', 'en')).toBe('15:30');
  });

  it('Given_ADayKey_When_DaysAreAdded_Then_TheCalendarAdvancesAcrossMonthBoundaries', () => {
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });

  it('Given_ADayKey_When_StartIsComputed_Then_ItIsMidnightInAbidjan', () => {
    expect(dayStartIso('2026-12-22')).toBe('2026-12-22T00:00:00.000Z');
  });
});

describe('abidjanDateLong', () => {
  it('Given_AnInstant_When_Formatted_Then_WeekdayDayMonthAndYearInAbidjanTime', () => {
    expect(abidjanDateLong('2026-12-30T23:30:00Z', 'fr')).toBe('mercredi 30 décembre 2026');
  });
});
