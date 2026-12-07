import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Translation, TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { httpErrorDetail } from '@healthy/shared/http';

import en from './assets/en.json';
import fr from './assets/fr.json';
import { provideTestTransloco } from './transloco-testing';

/** Clés feuilles d'un dictionnaire, en notation pointée. */
const leafKeys = (tree: object, prefix = ''): string[] =>
  Object.entries(tree).flatMap(([key, value]) =>
    value && typeof value === 'object' ? leafKeys(value, `${prefix}${key}.`) : [`${prefix}${key}`],
  );

describe('shared translations (assets)', () => {
  it('Given_SharedFiles_When_Compared_Then_FrenchAndEnglishHaveTheSameKeys', () => {
    expect(leafKeys(fr).sort()).toEqual(leafKeys(en).sort());
  });

  it.each([
    'errors.establishment.not_member',
    'auth.signIn',
    'auth.signOut',
    'auth.signedInAs',
    'establishmentSelector.label',
    'establishmentSelector.placeholder',
    'establishmentSelector.single',
  ])('Given_SharedKey_When_Looked_Up_Then_PresentInBothLanguages (%s)', (key) => {
    expect(leafKeys(fr)).toContain(key);
    expect(leafKeys(en)).toContain(key);
  });

  it.each(['errors.gateway.upstream_unavailable', 'errors.gateway.upstream_timeout'])(
    'Given_GatewayErrorCode_When_Looked_Up_Then_TranslatedInBothLanguages (%s)',
    (key) => {
      expect(leafKeys(fr)).toContain(key);
      expect(leafKeys(en)).toContain(key);
    },
  );

  describe('httpErrorDetail with the shared dictionary', () => {
    const setup = async (lang: 'fr' | 'en'): Promise<TranslocoService> => {
      TestBed.configureTestingModule({
        providers: [provideTestTransloco({ fr: fr as Translation, en: en as Translation }, lang)],
      });
      const transloco = TestBed.inject(TranslocoService);
      await firstValueFrom(transloco.load(lang));
      return transloco;
    };

    const problem = (code: string, status: number): HttpErrorResponse =>
      new HttpErrorResponse({ status, error: { code, category: 'Internal' } });

    it('Given_GatewayUpstreamUnavailableProblem_When_FormattedInFrench_Then_TranslatedMessage', async () => {
      const transloco = await setup('fr');

      expect(httpErrorDetail(problem('gateway.upstream_unavailable', 502), transloco)).toBe(
        fr.errors.gateway.upstream_unavailable,
      );
    });

    it('Given_GatewayUpstreamTimeoutProblem_When_FormattedInEnglish_Then_TranslatedMessage', async () => {
      const transloco = await setup('en');

      expect(httpErrorDetail(problem('gateway.upstream_timeout', 504), transloco)).toBe(
        en.errors.gateway.upstream_timeout,
      );
    });

    it.each(['fr', 'en'] as const)('Given_NotMemberProblem_When_FormattedIn_%s_Then_TranslatedMessage', async (lang) => {
      const transloco = await setup(lang);

      const message = httpErrorDetail(problem('establishment.not_member', 403), transloco);

      expect(message).toBe((lang === 'fr' ? fr : en).errors.establishment.not_member);
      expect(message).not.toBe((lang === 'fr' ? fr : en).httpError.forbidden);
    });

    it('Given_UnknownCode_When_Formatted_Then_FallsBackToStatusMessage', async () => {
      const transloco = await setup('en');

      expect(httpErrorDetail(problem('unknown.code', 502), transloco)).toBe(en.httpError.server);
    });
  });
});
