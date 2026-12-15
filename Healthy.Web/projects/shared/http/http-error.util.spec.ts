import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '@healthy/shared/i18n';
import { httpErrorDetail } from './http-error.util';

const EN = {
  httpError: {
    network: 'Network error: check the Gateway URL and CORS.',
    unauthorized: 'Unauthorized: sign in or check your token.',
    forbidden: 'Forbidden: your account lacks the required role.',
    notFound: 'Not found.',
    conflict: 'Conflict with the current state of the data.',
    validation: 'The submitted data is invalid.',
    tooManyRequests: 'Too many requests: try again shortly.',
    server: 'Server error: try again later.',
    generic: 'HTTP error {{status}}.',
    unexpected: 'An unexpected error occurred.',
    missingDocuments: 'To upload: {{documents}}.',
  },
  documentKinds: { diploma: 'Diploma', identity: 'Identity document' },
  errors: {
    auth: { unauthenticated: 'You are not signed in. Sign in again.' },
    common: {
      validation: 'The submitted data is invalid (by code).',
      conflict: 'Conflict with the current state (by code).',
      route_not_found: 'Route not found (by code).',
    },
    staff: { missing_document: 'A required document is missing.' },
    establishment: { not_member: 'You are not a member of this establishment.' },
  },
};

const FR = {
  httpError: {
    network: 'Erreur réseau : vérifiez l’URL de la passerelle et CORS.',
    unauthorized: 'Non autorisé : connectez-vous ou vérifiez votre jeton.',
    forbidden: 'Accès refusé : votre compte n’a pas le rôle requis.',
    notFound: 'Introuvable.',
    conflict: 'Conflit avec l’état actuel des données.',
    validation: 'Les données envoyées sont invalides.',
    tooManyRequests: 'Trop de requêtes : réessayez dans un instant.',
    server: 'Erreur du serveur : réessayez plus tard.',
    generic: 'Erreur HTTP {{status}}.',
    unexpected: 'Une erreur inattendue est survenue.',
    missingDocuments: 'À déposer : {{documents}}.',
  },
  documentKinds: { diploma: 'Diplôme', identity: 'Pièce d’identité' },
  errors: {
    auth: { unauthenticated: 'Vous n’êtes pas connecté. Reconnectez-vous.' },
    staff: { missing_document: 'Une pièce justificative obligatoire est manquante.' },
  },
};

const httpError = (init: { status: number; error?: unknown; statusText?: string }): HttpErrorResponse =>
  new HttpErrorResponse({ url: '/api/v1/Patients', ...init });

describe('httpErrorDetail', () => {
  let transloco: TranslocoService;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN, fr: FR })] });
    transloco = TestBed.inject(TranslocoService);
    await Promise.all([firstValueFrom(transloco.load('en')), firstValueFrom(transloco.load('fr'))]);
  });

  it('Given_ProblemJsonWithDetail_When_Formatted_Then_ReturnsStatusMessageThenApiDetail', () => {
    const err = httpError({ status: 400, error: { title: 'Bad Request', detail: 'Email is invalid.' } });

    expect(httpErrorDetail(err, transloco)).toBe('The submitted data is invalid. Email is invalid.');
  });

  it('Given_AProblemJsonReadAsText_When_Formatted_Then_ItIsParsedAndTheCodeIsTranslated', () => {
    // Recette de l'itération 13 (ANO-13-003) : une opération à réponse 204 est lue en texte (`responseType: 'text'`) par le
    // client généré ; son refus arrive alors en chaîne JSON et seul « Conflit… » s'affichait.
    const body = JSON.stringify({ status: 409, code: 'establishment.not_member', detail: 'Not a member.' });
    const err = httpError({ status: 409, error: body });

    expect(httpErrorDetail(err, transloco)).toBe('You are not a member of this establishment.');
  });

  it('Given_AnErrorBodyThatIsPlainText_When_Formatted_Then_OnlyTheStatusMessageIsShown', () => {
    const err = httpError({ status: 409, error: 'upstream says no' });

    expect(httpErrorDetail(err, transloco)).toBe('Conflict with the current state of the data.');
  });

  it('Given_AnErrorBodyThatIsAJsonScalar_When_Formatted_Then_OnlyTheStatusMessageIsShown', () => {
    const err = httpError({ status: 409, error: '42' });

    expect(httpErrorDetail(err, transloco)).toBe('Conflict with the current state of the data.');
  });

  it('Given_ProblemJsonWithTitleOnly_When_Formatted_Then_ReturnsStatusMessageWithoutTitle', () => {
    const err = httpError({ status: 404, error: { title: 'Not Found' } });

    expect(httpErrorDetail(err, transloco)).toBe('Not found.');
  });

  it('Given_ProblemJsonWithValidationErrors_When_Formatted_Then_ReturnsFieldMessages', () => {
    // AN-07-01 : les messages de champ du dictionnaire `errors` sont restitués (le test précédent figeait le retour du seul titre).
    const err = httpError({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { FirstName: ['First name is required.'], Email: ['Email is invalid.', 'Email is too long.'] },
      },
    });

    const message = httpErrorDetail(err, transloco);

    expect(message).toBe('The submitted data is invalid. First name is required. Email is invalid. Email is too long.');
  });

  it('Given_NetworkError_When_Formatted_Then_ReturnsNetworkMessage', () => {
    const err = httpError({ status: 0, error: new ProgressEvent('error') });

    expect(httpErrorDetail(err, transloco)).toBe('Network error: check the Gateway URL and CORS.');
  });

  it('Given_Unauthorized_When_Formatted_Then_ReturnsSignInMessage', () => {
    const err = httpError({ status: 401, error: null });

    expect(httpErrorDetail(err, transloco)).toBe('Unauthorized: sign in or check your token.');
  });

  it.each([
    [403, 'Forbidden: your account lacks the required role.'],
    [404, 'Not found.'],
    [409, 'Conflict with the current state of the data.'],
    [422, 'The submitted data is invalid.'],
    [429, 'Too many requests: try again shortly.'],
    [500, 'Server error: try again later.'],
    [503, 'Server error: try again later.'],
  ])('Given_Status%i_When_Formatted_Then_ReturnsMatchingMessage', (status, expected) => {
    const err = httpError({ status, error: null });

    expect(httpErrorDetail(err, transloco)).toBe(expected);
  });

  it('Given_UnmappedStatus_When_Formatted_Then_ReturnsGenericMessageWithStatusAndTitle', () => {
    const err = httpError({ status: 418, error: { title: 'I am a teapot' } });

    expect(httpErrorDetail(err, transloco)).toBe('HTTP error 418. I am a teapot');
  });

  it('Given_PlainTextBody_When_Formatted_Then_ReturnsStatusMessage', () => {
    const err = httpError({ status: 502, error: 'upstream down' });

    expect(httpErrorDetail(err, transloco)).toBe('Server error: try again later.');
  });

  it('Given_FrenchActiveLang_When_Formatted_Then_ReturnsFrenchStatusMessageAndApiDetailUnchanged', () => {
    transloco.setActiveLang('fr');
    const err = httpError({ status: 404, error: { title: 'Not Found', detail: 'Staff member 42 was not found.' } });

    expect(httpErrorDetail(err, transloco)).toBe('Introuvable. Staff member 42 was not found.');
  });

  it('Given_ProblemWithKnownCode_When_Formatted_Then_ReturnsTranslatedCodeMessageInsteadOfStatusMessage', () => {
    const err = httpError({
      status: 401,
      error: { code: 'auth.unauthenticated', detail: 'Authentication is required to access this resource.' },
    });

    expect(httpErrorDetail(err, transloco)).toBe('You are not signed in. Sign in again.');
  });

  it('Given_ProblemWithKnownCodeAndFrenchLang_When_Formatted_Then_ReturnsFrenchCodeMessage', () => {
    transloco.setActiveLang('fr');
    const err = httpError({ status: 401, error: { code: 'auth.unauthenticated' } });

    expect(httpErrorDetail(err, transloco)).toBe('Vous n’êtes pas connecté. Reconnectez-vous.');
  });

  it('Given_ProblemWithCodeAndFieldErrors_When_Formatted_Then_CodeMessageIsFollowedByFieldMessages', () => {
    const err = httpError({
      status: 400,
      error: { code: 'common.validation', errors: { Email: ['Email is invalid.'] } },
    });

    expect(httpErrorDetail(err, transloco)).toBe('The submitted data is invalid (by code). Email is invalid.');
  });

  it('Given_GenericCodeWithBusinessDetail_When_Formatted_Then_DetailFollowsTranslatedMessage', () => {
    const validation = httpError({
      status: 400,
      error: { code: 'common.validation', detail: "'First Name' must not be empty." },
    });
    const conflict = httpError({
      status: 409,
      error: { code: 'common.conflict', detail: 'The appointment overlaps an existing one.' },
    });

    expect(httpErrorDetail(validation, transloco)).toBe(
      "The submitted data is invalid (by code). 'First Name' must not be empty.",
    );
    expect(httpErrorDetail(conflict, transloco)).toBe(
      'Conflict with the current state (by code). The appointment overlaps an existing one.',
    );
  });

  it('Given_GenericCodeWithEmptyDetailAndFieldErrors_When_Formatted_Then_DetailIsSkipped', () => {
    const err = httpError({
      status: 400,
      error: { code: 'common.validation', detail: '', errors: { Email: ['Email is invalid.'] } },
    });

    expect(httpErrorDetail(err, transloco)).toBe('The submitted data is invalid (by code). Email is invalid.');
  });

  it('Given_SpecificCodeWithDetail_When_Formatted_Then_DetailIsNotRepeated', () => {
    const err = httpError({ status: 404, error: { code: 'common.route_not_found', detail: 'No route.' } });

    expect(httpErrorDetail(err, transloco)).not.toContain('No route.');
  });

  it('Given_MissingDocumentCode_When_FormattedInFrench_Then_TheMissingPiecesAreTranslatedAndTheEnglishDetailIsDropped', () => {
    transloco.setActiveLang('fr');
    const err = httpError({
      status: 400,
      error: {
        code: 'staff.missing_document',
        detail: 'Missing document(s) for the submission: diploma, identity.',
        missingDocuments: ['diploma', 'identity'],
      },
    });

    expect(httpErrorDetail(err, transloco)).toBe(
      'Une pièce justificative obligatoire est manquante. À déposer : Diplôme, Pièce d’identité.',
    );
  });

  it('Given_MissingDocumentCode_When_FormattedInEnglish_Then_TheMissingPiecesAreTranslated', () => {
    const err = httpError({
      status: 400,
      error: { code: 'staff.missing_document', detail: 'Missing document(s) for the submission: diploma.', missingDocuments: ['diploma'] },
    });

    expect(httpErrorDetail(err, transloco)).toBe('A required document is missing. To upload: Diploma.');
  });

  it('Given_AnUnknownMissingDocumentKind_When_Formatted_Then_ItsCodeIsShown', () => {
    const err = httpError({
      status: 400,
      error: { code: 'staff.missing_document', missingDocuments: ['diploma', 'new_kind'] },
    });

    expect(httpErrorDetail(err, transloco)).toBe('A required document is missing. To upload: Diploma, new_kind.');
  });

  it('Given_ProblemWithUnknownCode_When_Formatted_Then_FallsBackToStatusMessageAndApiDetail', () => {
    const err = httpError({ status: 409, error: { code: 'appointment.slot_unavailable', detail: 'Slot taken.' } });

    expect(httpErrorDetail(err, transloco)).toBe('Conflict with the current state of the data. Slot taken.');
  });

  it('Given_CodeKnownInEnglishOnly_When_FrenchActive_Then_FallsBackToStatusMessage', () => {
    transloco.setActiveLang('fr');
    const err = httpError({ status: 403, error: { code: 'establishment.not_member' } });

    expect(httpErrorDetail(err, transloco)).toBe('Accès refusé : votre compte n’a pas le rôle requis.');
  });

  it('Given_ProblemWithNonStringCode_When_Formatted_Then_FallsBackToStatusMessage', () => {
    const err = httpError({ status: 404, error: { code: 42 } });

    expect(httpErrorDetail(err, transloco)).toBe('Not found.');
  });

  it('Given_NonHttpError_When_Formatted_Then_ReturnsGenericMessage', () => {
    expect(httpErrorDetail(new Error('boom'), transloco)).toBe('An unexpected error occurred.');
    expect(httpErrorDetail(undefined, transloco)).toBe('An unexpected error occurred.');
  });
});
