import en from '../../public/i18n/en.json';
import fr from '../../public/i18n/fr.json';

describe('devise affichée (décision du 28/12/2026)', () => {
  it.each([
    ['fr', fr],
    ['en', en],
  ])('Given_TheTranslations_When_Read_Then_NoAmountOrLabelShowsTheIsoCode (%s)', (_lang, translations) => {
    expect(JSON.stringify(translations)).not.toContain('XOF');
  });
});
