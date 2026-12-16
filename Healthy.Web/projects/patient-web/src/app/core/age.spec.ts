import { isAdult } from './age';

describe('isAdult (RG-003)', () => {
  const today = new Date(2026, 11, 14);

  it('Given_ABirthdayToday_When_Checking_Then_TheBirthdayMakesThePersonAdult', () => {
    expect(isAdult('2008-12-14', today)).toBe(true);
  });

  it('Given_TheDayBeforeTheEighteenthBirthday_When_Checking_Then_NotAdult', () => {
    expect(isAdult('2008-12-15', today)).toBe(false);
  });

  it('Given_AnOldDate_When_CheckingWithoutADate_Then_AdultAtTheCurrentDay', () => {
    expect(isAdult('1980-01-01')).toBe(true);
    expect(isAdult('2999-01-01')).toBe(false);
  });
});
