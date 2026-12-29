import { openingHoursLines } from './opening-hours';

describe('openingHoursLines (ANO-17-009)', () => {
  const WEEK = { friday: ['08:00-17:00'], monday: ['08:00-12:00', '14:00-17:00'], wednesday: ['08:00-17:00'] };

  it('Given_DaysInAnyOrder_When_Presented_Then_TheyAreTranslatedFromMondayToSunday', () => {
    expect(openingHoursLines(WEEK, 'fr')).toEqual(['Lundi : 08:00 – 12:00, 14:00 – 17:00', 'Mercredi : 08:00 – 17:00', 'Vendredi : 08:00 – 17:00']);
    expect(openingHoursLines(WEEK, 'en')[0]).toBe('Monday : 08:00 – 12:00, 14:00 – 17:00');
  });

  it('Given_AFreeText_When_Presented_Then_ItIsShownAlone', () => {
    expect(openingHoursLines({ text: ' Lun-Ven 8h-17h ' }, 'fr')).toEqual(['Lun-Ven 8h-17h']);
  });

  it('Given_AnUnknownKey_When_Presented_Then_ItFollowsTheDaysAsEntered', () => {
    expect(openingHoursLines({ garde: '24 h', sunday: '9h-12h' }, 'fr')).toEqual(['Dimanche : 9h-12h', 'garde : 24 h']);
  });

  it.each([undefined, {}, { text: '  ' }, { monday: ' ', tuesday: [], wednesday: null, closed: false }])('Given_NothingReadable_When_Presented_Then_NoLine (%o)', (hours) => {
    expect(openingHoursLines(hours, 'fr')).toEqual([]);
  });
});
