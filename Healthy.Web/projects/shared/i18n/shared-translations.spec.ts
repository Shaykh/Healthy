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

  // Recette de l'itération 13 (ANO-13-004) : tout code d'erreur stable documenté dans openapi.yaml pour les comptes patients
  // et les consentements est traduit ; `access.out_of_scope` (404 indistinguable, D3) manquait et le `detail` anglais s'affichait.
  it.each([
    'access.out_of_scope',
    'compliance.consent_requires_legal_representative',
    'compliance.unknown_consent_kind',
    'compliance.unknown_consent_version',
    'patient.deletion_already_requested',
    'patient.deletion_blocked_by_dependent',
    'patient.guardian_limit_reached',
    'patient.invalid_coverage',
    'patient.invalid_phone',
    'patient.last_legal_representative',
    'patient.legal_representative_required',
    'patient.not_found',
    'patient.phone_already_used',
    'patient.profile_not_found',
    'patient.underage',
  ])('Given_PatientAccountErrorCode_When_Looked_Up_Then_TranslatedInBothLanguages (%s)', (code) => {
    expect(leafKeys(fr)).toContain(`errors.${code}`);
    expect(leafKeys(en)).toContain(`errors.${code}`);
  });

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

    it.each(['fr', 'en'] as const)('Given_OutOfScopeProblem_When_FormattedIn_%s_Then_OneTranslatedMessageWithoutTheServerDetail', async (lang) => {
      const transloco = await setup(lang);
      const error = new HttpErrorResponse({
        status: 404,
        error: { code: 'access.out_of_scope', category: 'NotFound', detail: 'The resource was not found.' },
      });

      const message = httpErrorDetail(error, transloco);

      expect(message).toBe((lang === 'fr' ? fr : en).errors.access.out_of_scope);
      if (lang === 'fr') {
        expect(message).not.toContain('The resource was not found.');
      }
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

describe('shared translations (agenda, itération 15)', () => {
  it.each([
    'appointment.consent_required',
    'appointment.profile_incomplete',
    'appointment.availability_overlap',
    'appointment.invalid_cancellation',
    'appointment.waitlist_entry_not_found',
    'appointment.invalid_slot',
    'appointment.invalid_transition',
    'appointment.invalid_availability_rule',
    'appointment.invalid_slot_query',
    'appointment.invalid_block',
    'appointment.invalid_agenda_query',
    'appointment.block_has_appointments',
    'appointment.block_overlap',
    'appointment.agenda_not_allowed',
    'appointment.professional_not_found',
    'appointment.block_not_found',
    'appointment.availability_rule_not_found',
  ])('Given_AppointmentErrorCode_When_Looked_Up_Then_TranslatedInBothLanguages (%s)', (code) => {
    expect(leafKeys(fr)).toContain(`errors.${code}`);
    expect(leafKeys(en)).toContain(`errors.${code}`);
  });
});
