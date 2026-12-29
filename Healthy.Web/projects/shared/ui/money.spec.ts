import { TestBed } from '@angular/core/testing';

import { provideTestTransloco } from '../i18n/transloco-testing';
import { formatXof, XofPipe } from './money';

describe('formatXof', () => {
  it.each([
    ['en', '15,000\u00a0FCFA'],
    ['fr', '15\u202f000\u00a0FCFA'],
  ])('Given_AnAmount_When_Formatted_Then_ThousandsAreSeparatedAndTheUnitIsFcfa (%s)', (lang, expected) => {
    expect(formatXof(15000, lang)).toBe(expected);
  });

  it('Given_NoAmount_When_Formatted_Then_NothingIsShown', () => {
    expect(formatXof(undefined, 'fr')).toBe('');
  });

  it('Given_TheActiveLanguage_When_Piped_Then_TheAmountFollowsIt', () => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: {} })] });

    expect(TestBed.runInInjectionContext(() => new XofPipe()).transform(15000)).toBe('15,000\u00a0FCFA');
  });
});
