import { mergeTranslations } from './merge-translations';

describe('mergeTranslations', () => {
  it('Given_DisjointKeys_When_Merged_Then_UnionOfBoth', () => {
    expect(mergeTranslations({ a: '1' }, { b: '2' })).toEqual({ a: '1', b: '2' });
  });

  it('Given_SameLeafKey_When_Merged_Then_OverrideWins', () => {
    expect(mergeTranslations({ a: 'base' }, { a: 'app' })).toEqual({ a: 'app' });
  });

  it('Given_SameSubtree_When_Merged_Then_MergedKeyByKeyInDepth', () => {
    const base = { errors: { common: { x: 'bx', y: 'by' }, auth: { z: 'bz' } } };
    const override = { errors: { common: { y: 'oy' } } };

    expect(mergeTranslations(base, override)).toEqual({
      errors: { common: { x: 'bx', y: 'oy' }, auth: { z: 'bz' } },
    });
  });

  it('Given_LeafOverridingSubtree_When_Merged_Then_OverrideReplacesSubtree', () => {
    expect(mergeTranslations({ a: { b: '1' } }, { a: 'flat' })).toEqual({ a: 'flat' });
  });

  it('Given_Inputs_When_Merged_Then_NeitherInputIsMutated', () => {
    const base = { errors: { x: 'bx' } };
    const override = { errors: { y: 'oy' } };

    mergeTranslations(base, override);

    expect(base).toEqual({ errors: { x: 'bx' } });
    expect(override).toEqual({ errors: { y: 'oy' } });
  });
});
