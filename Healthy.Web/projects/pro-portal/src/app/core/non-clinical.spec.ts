import { isNonClinicalOnly } from './non-clinical';

const member = (...roles: string[]) => ({ id: crypto.randomUUID(), roles });

describe('isNonClinicalOnly (RCT-12-17)', () => {
  it.each([['secretary'], ['reception'], ['establishment_billing']])(
    'Given_OnlyTheNonClinicalRole%s_When_Evaluated_Then_True',
    (role) => {
      expect(isNonClinicalOnly([member(role)])).toBe(true);
    },
  );

  it('Given_SeveralMembershipsAllNonClinical_When_Evaluated_Then_True', () => {
    expect(isNonClinicalOnly([member('secretary', 'reception'), member('establishment_billing')])).toBe(true);
  });

  it.each([['practitioner'], ['replacement'], ['establishment_admin']])(
    'Given_AMembershipWithTheRole%s_When_Evaluated_Then_False',
    (role) => {
      expect(isNonClinicalOnly([member('secretary'), member('reception', role)])).toBe(false);
    },
  );

  it('Given_NoMembership_When_Evaluated_Then_False', () => {
    expect(isNonClinicalOnly([])).toBe(false);
  });
});
