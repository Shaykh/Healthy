import { toProfileInput } from './patient-input';

describe('toProfileInput', () => {
  const profile = {
    firstName: 'Awa',
    lastName: 'Koné',
    dateOfBirth: '1990-04-02',
    gender: 'female',
    address: 'Cocody',
    communeCode: 'ABJ-COCODY',
    email: 'awa@example.org',
    emergencyContact: { name: 'Moussa', phone: '+2250700000009' },
    coverages: [{ kind: 'cmu' as const, number: '123' }],
    phone: '+2250700000001',
    id: 'p-1',
  };

  it('Given_AProfile_When_Converted_Then_AllWritableFieldsAreKeptAndThePhoneIsDropped', () => {
    const input = toProfileInput(profile);

    expect(input).toEqual({
      firstName: 'Awa',
      lastName: 'Koné',
      dateOfBirth: '1990-04-02',
      gender: 'female',
      address: 'Cocody',
      communeCode: 'ABJ-COCODY',
      email: 'awa@example.org',
      emergencyContact: { name: 'Moussa', phone: '+2250700000009' },
      coverages: [{ kind: 'cmu', number: '123' }],
    });
    expect('phone' in input).toBe(false);
  });

  it('Given_Changes_When_Converted_Then_TheyOverrideTheProfile', () => {
    expect(toProfileInput(profile, { coverages: [] }).coverages).toEqual([]);
  });
});
