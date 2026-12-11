import { orEmpty } from './text';

describe('orEmpty', () => {
  it('Given_AbsentValues_When_Read_Then_EmptyString', () => {
    expect(orEmpty(undefined)).toBe('');
    expect(orEmpty(null)).toBe('');
  });

  it('Given_AText_When_Read_Then_Unchanged', () => {
    expect(orEmpty('Awa')).toBe('Awa');
  });
});
