import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import {
  getMyProfessionalProfile,
  listReferentials,
  listVerificationDocuments,
  ProfessionalProfile,
  submitProfessionalForVerification,
  updateMyProfessionalProfile,
  uploadVerificationDocument,
} from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { TokenRefreshService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { DOCUMENT_KINDS, EN, ERR } from '../../testing/translations';
import { DOCUMENT_PROJECTION_WAIT, ProfileComponent } from './profile.component';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';

let notifications: FakeNotifications;

const PROFESSIONS = [
  { code: 'doctor', label: 'Médecin', active: true, requiresOrderRegistration: true },
  { code: 'nurse', label: 'Infirmier', active: true, requiresOrderRegistration: false },
];
const SPECIALTIES = [{ code: 'cardiology', label: 'Cardiologie', active: true }];

const profile = (overrides: Partial<ProfessionalProfile> = {}): ProfessionalProfile => ({
  id: 'p-1',
  firstName: 'Awa',
  lastName: 'Traoré',
  profession: 'doctor',
  orderNumber: 'CI-123',
  specialtyCodes: ['cardiology'],
  verificationStatus: 'draft',
  documents: [],
  ...overrides,
});

describe('ProfileComponent (US-007, D16)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<ProfileComponent>;
  let el: HTMLElement;
  let refreshUntil: ReturnType<typeof vi.fn>;

  /** Compte simulé : Keycloak actif, appartenances et noms du jeton (RCT-12-17, RCT-12-18). */
  interface Account {
    keycloak?: boolean;
    memberships?: EstablishmentMembership[];
    givenName?: string | null;
    familyName?: string | null;
  }

  const create = async (existing: ProfessionalProfile | 'none', account: Account = {}): Promise<void> => {
    api = new FakeApi()
      .on(getMyProfessionalProfile, () => {
        if (existing === 'none') {
          throw problem(404, 'staff.professional_not_found');
        }
        return existing;
      })
      .on(listReferentials, (p: { kind: string }) => (p.kind === 'professions' ? PROFESSIONS : SPECIALTIES))
      // Justificatifs déposés, lus dans Compliance : par défaut, ceux de la projection de Staff.
      .on(listVerificationDocuments, () => (existing === 'none' ? [] : (existing.documents ?? [])));
    refreshUntil = vi.fn(() => Promise.resolve(true));
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: TokenRefreshService, useValue: { refreshUntil } },
        {
          provide: AuthService,
          useValue: {
            isKeycloakEnabled: () => account.keycloak ?? false,
            establishments: () => account.memberships ?? [],
            givenName: () => account.givenName ?? null,
            familyName: () => account.familyName ?? null,
          },
        },
        { provide: DOCUMENT_PROJECTION_WAIT, useValue: { intervalMs: 0, timeoutMs: 1_000 } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(ProfileComponent);
    el = fixture.nativeElement as HTMLElement;
    await settle();
  };

  const settle = async (): Promise<void> => {
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  /** Ouvre le formulaire du profil (affiché à la demande, RCT-12-14). */
  const openForm = async (): Promise<void> => {
    (el.querySelector('.profile__open-form') as HTMLButtonElement).click();
    await settle();
  };

  const type = async (name: string, value: string): Promise<void> => {
    const input = el.querySelector(`[formControlName="${name}"]`) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };

  const pick = async (name: string, value: string): Promise<void> => {
    const select = el.querySelector(`select[formControlName="${name}"]`) as HTMLSelectElement;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await settle();
  };

  const submitForm = async (): Promise<void> => {
    (el.querySelector('form.profile__form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await settle();
  };

  const upload = async (kind: string, file: File): Promise<void> => {
    const input = el.querySelector(`input[type=file][data-kind="${kind}"]`) as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    await settle();
  };

  it('Given_NoProfileYet_When_Opened_Then_AnEmptyFormIsShownWithoutSubmitOrDocuments', async () => {
    await create('none');
    await openForm();

    expect((el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('');
    expect(el.querySelector('.profile__submit')).toBeNull();
    expect(el.querySelector('input[type=file]')).toBeNull();
    expect(el.querySelector('.profile__error')).toBeNull();
  });

  it('Given_EmptyForm_When_Saved_Then_RequiredFieldsAreReportedAndNothingIsSent', async () => {
    await create('none');
    await openForm();

    await submitForm();

    expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(0);
    expect(el.querySelectorAll('mat-error').length).toBeGreaterThanOrEqual(3);
  });

  it('Given_ProfessionWithOrder_When_NumberIsMissing_Then_ItIsRequiredButNotForOtherProfessions', async () => {
    await create('none');
    await openForm();
    await type('firstName', 'Awa');
    await type('lastName', 'Traoré');
    await pick('profession', 'doctor');

    await submitForm();
    expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(0);
    expect(el.querySelector('.profile__order-required')).not.toBeNull();

    await pick('profession', 'nurse');
    api.on(updateMyProfessionalProfile, () => profile({ profession: 'nurse', orderNumber: undefined }));
    await submitForm();
    expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(1);
  });

  it('Given_AChosenGender_When_Saved_Then_ItIsSent', async () => {
    await create('none');
    await openForm();
    api.on(updateMyProfessionalProfile, () => profile());
    await type('firstName', 'Awa');
    await type('lastName', 'Traoré');
    await pick('profession', 'doctor');
    await type('orderNumber', 'CI-123');
    await pick('gender', 'male');

    await submitForm();

    expect(api.paramsOf(updateMyProfessionalProfile)[0]).toMatchObject({ body: { gender: 'male' } });
  });

  it('Given_ValidForm_When_FirstSaved_Then_ProfileIsCreatedAndTheTokenIsRefreshedUntilProfessionalId', async () => {
    await create('none');
    await openForm();
    api.on(updateMyProfessionalProfile, () => profile());
    await type('firstName', 'Awa');
    await type('lastName', 'Traoré');
    await pick('profession', 'doctor');
    await type('orderNumber', 'CI-123');

    await submitForm();

    expect(api.paramsOf(updateMyProfessionalProfile)[0]).toMatchObject({
      body: { firstName: 'Awa', lastName: 'Traoré', profession: 'doctor', orderNumber: 'CI-123' },
    });
    expect(refreshUntil).toHaveBeenCalledTimes(1);
    const isReady = refreshUntil.mock.calls[0][0] as (auth: { professionalId: () => string | null }) => boolean;
    expect(isReady({ professionalId: () => 'p-1' })).toBe(true);
    expect(isReady({ professionalId: () => null })).toBe(false);
    expect(el.querySelector('.profile__saved')).not.toBeNull();
    expect(el.querySelector('.profile__submit')).not.toBeNull();
  });

  it('Given_TheClaimNeverAppears_When_FirstSaved_Then_AnExplicitPendingMessageIsShown', async () => {
    await create('none');
    await openForm();
    refreshUntil.mockResolvedValue(false);
    api.on(updateMyProfessionalProfile, () => profile());
    await type('firstName', 'Awa');
    await type('lastName', 'Traoré');
    await pick('profession', 'nurse');

    await submitForm();

    expect(el.querySelector('.profile__pending')?.textContent).toContain('in progress');
  });

  it('Given_AnExistingProfile_When_Saved_Then_NoTokenRefreshIsNeeded', async () => {
    await create(profile());
    await openForm();
    api.on(updateMyProfessionalProfile, () => profile({ bio: 'x' }));

    await submitForm();

    expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(1);
    expect(refreshUntil).not.toHaveBeenCalled();
    expect(notifications.summaries('success')).toEqual(['Profile saved.']);
  });

  it('Given_ARefusedSave_When_ProblemReturned_Then_TheTranslatedMessageByCodeIsShown', async () => {
    await create(profile());
    await openForm();
    api.on(updateMyProfessionalProfile, () => {
      throw problem(400, 'staff.invalid_referential_code');
    });

    await submitForm();

    expect(el.querySelector('.profile__error')?.textContent).toContain(ERR.staff.invalid_referential_code);
  });

  it('Given_ARejectedProfile_When_Opened_Then_TheReasonIsInADangerBannerAndResubmissionIsPossible', async () => {
    await create(profile({ verificationStatus: 'rejected', rejectionReason: 'Diplôme illisible' }));

    expect(el.querySelector('.profile__rejection')?.textContent).toContain('Diplôme illisible');
    api.on(submitProfessionalForVerification, () => profile({ verificationStatus: 'pending' }));
    (el.querySelector('.profile__submit') as HTMLButtonElement).click();
    await settle();

    expect(api.paramsOf(submitProfessionalForVerification)).toHaveLength(1);
    expect(el.querySelector('.profile__status')?.textContent).toContain('Pending');
    expect(el.querySelector('.profile__rejection')).toBeNull();
    expect(el.querySelector('.profile__submit')).toBeNull();
  });

  it('Given_AMissingDocument_When_Submitted_Then_TheTranslatedMessageNamesItWithoutTheServerDetail', async () => {
    await create(profile());
    api.on(submitProfessionalForVerification, () => {
      throw problem(400, 'staff.missing_document', 'Missing document(s) for the submission: diploma.', {
        missingDocuments: ['diploma'],
      });
    });

    (el.querySelector('.profile__submit') as HTMLButtonElement).click();
    await settle();

    const text = el.querySelector('.profile__error')?.textContent ?? '';
    expect(text).toContain(ERR.staff.missing_document);
    expect(text).toContain(DOCUMENT_KINDS.diploma);
    expect(text).not.toContain('Missing document');
    // Pièce absente de Compliance aussi : aucune nouvelle tentative.
    expect(api.paramsOf(submitProfessionalForVerification)).toHaveLength(1);
    expect(notifications.summaries('error')[0]).toContain(ERR.staff.missing_document);
  });

  it('Given_AVerifiedProfile_When_Opened_Then_TheVerifiedBadgeIsShownWithoutSubmit', async () => {
    await create(profile({ verificationStatus: 'verified' }));

    expect(el.querySelector('.profile__verified-badge')).not.toBeNull();
    expect(el.querySelector('.profile__submit')).toBeNull();
  });

  it('Given_ADraftProfile_When_Opened_Then_UploadedKindsAreMarkedAndOrderRowFollowsTheProfession', async () => {
    await create(profile({ documents: [{ id: 'd1', kind: 'diploma' }] }));

    expect(el.querySelector('[data-kind-row="diploma"] .profile__doc-done')).not.toBeNull();
    expect(el.querySelector('[data-kind-row="identity"] .profile__doc-done')).toBeNull();
    expect(el.querySelector('[data-kind-row="order_registration"]')).not.toBeNull();

    await openForm();
    await pick('profession', 'nurse');
    expect(el.querySelector('[data-kind-row="order_registration"]')).toBeNull();
  });

  it('Given_ADraftProfile_When_Opened_Then_EachRequiredDocumentIsMarkedWithAnAsteriskAndALegend', async () => {
    await create(profile());

    const rows = Array.from(el.querySelectorAll('[data-kind-row]'));
    expect(rows.map((row) => row.getAttribute('data-kind-row'))).toEqual(['diploma', 'order_registration', 'identity']);
    for (const row of rows) {
      expect(row.querySelector('.hy-required-marker')?.textContent?.trim()).toBe('*');
      const input = row.querySelector('input[type=file]') as HTMLInputElement;
      expect(input.getAttribute('aria-required')).toBe('true');
      expect(input.getAttribute('aria-label')).toContain('(required)');
    }
    expect(el.querySelector('.profile__doc-legend .hy-required-marker')).not.toBeNull();
  });

  it('Given_AProfessionWithOrder_When_Selected_Then_TheOrderNumberIsMarkedRequiredOnlyForIt', async () => {
    await create(profile());
    await openForm();
    const orderField = (): Element | null =>
      el.querySelector('input[formControlName="orderNumber"]')?.closest('mat-form-field') ?? null;

    expect(orderField()?.querySelector('.mat-mdc-form-field-required-marker')).not.toBeNull();

    await pick('profession', 'nurse');
    expect(orderField()?.querySelector('.mat-mdc-form-field-required-marker')).toBeNull();
  });

  it('Given_AProfessionWithoutOrder_When_Selected_Then_ThePracticeAuthorisationIsRequestedAndUploadable', async () => {
    await create(profile());
    expect(el.querySelector('[data-kind-row="practice_authorisation"]')).toBeNull();
    api.on(uploadVerificationDocument, () => ({ id: 'd3', kind: 'practice_authorisation' }));

    await openForm();
    await pick('profession', 'nurse');
    const row = el.querySelector('[data-kind-row="practice_authorisation"]');
    expect(row?.textContent).toContain('Practice authorisation');
    await upload('practice_authorisation', new File(['%PDF'], 'autorisation.pdf', { type: 'application/pdf' }));

    expect(api.paramsOf(uploadVerificationDocument)[0]).toMatchObject({ body: { kind: 'practice_authorisation' } });
  });

  it('Given_AWrongFileType_When_Picked_Then_RefusedBeforeSending', async () => {
    await create(profile());

    await upload('diploma', new File(['x'], 'a.exe', { type: 'application/x-msdownload' }));

    expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
    expect(el.querySelector('.profile__error')?.textContent).toContain('PDF, JPEG or PNG');
    expect(notifications.summaries('error')).toHaveLength(1);
  });

  it('Given_ATooLargeFile_When_Picked_Then_RefusedBeforeSending', async () => {
    await create(profile());
    const big = new File(['x'], 'big.pdf', { type: 'application/pdf' });
    Object.defineProperty(big, 'size', { value: 11 * 1024 * 1024 });

    await upload('diploma', big);

    expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
    expect(el.querySelector('.profile__error')?.textContent).toContain('10 MB');
  });

  it('Given_NoFileSelected_When_Changed_Then_NothingHappens', async () => {
    await create(profile());
    const input = el.querySelector('input[type=file][data-kind="diploma"]') as HTMLInputElement;
    input.dispatchEvent(new Event('change'));
    await settle();

    expect(api.paramsOf(uploadVerificationDocument)).toHaveLength(0);
  });

  it('Given_AValidFile_When_Picked_Then_UploadedWithSubjectKindAndIdempotencyKeyThenListed', async () => {
    await create(profile());
    api.on(uploadVerificationDocument, () => ({ id: 'd2', kind: 'diploma' }));
    api.on(listVerificationDocuments, () => [{ id: 'd2', kind: 'diploma' }]);

    await upload('diploma', new File(['%PDF'], 'diplome.pdf', { type: 'application/pdf' }));

    const params = api.paramsOf(uploadVerificationDocument)[0] as {
      'Idempotency-Key': string;
      body: { subjectId: string; kind: string; file: File };
    };
    expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(params.body).toMatchObject({ subjectId: 'p-1', kind: 'diploma' });
    expect(params.body.file.name).toBe('diplome.pdf');
    expect(el.querySelector('[data-kind-row="diploma"] .profile__doc-done')).not.toBeNull();
    expect(notifications.summaries('success')).toEqual(['Document uploaded.']);
  });

  it('Given_AFileUploaded_When_TheStaffProjectionIsNotYetUpdated_Then_TheKindIsMarkedUploadedAtOnce', async () => {
    await create(profile());
    let stored: { id: string; kind: string }[] = [];
    api.on(uploadVerificationDocument, () => {
      stored = [{ id: 'd2', kind: 'diploma' }];
      return stored[0];
    });
    api.on(listVerificationDocuments, () => stored);
    // La projection de Staff (événement compliance.verification-document-added, outbox) n'a pas encore suivi.
    api.on(getMyProfessionalProfile, () => profile({ documents: [] }));

    await upload('diploma', new File(['%PDF'], 'diplome.pdf', { type: 'application/pdf' }));

    expect(el.querySelector('[data-kind-row="diploma"] .profile__doc-done')).not.toBeNull();
    expect(api.paramsOf(listVerificationDocuments).at(-1)).toEqual({ subjectId: 'p-1' });
  });

  it('Given_DocumentsUploadedButNotYetProjected_When_Submitted_Then_TheSubmissionIsRetriedUntilAccepted', async () => {
    const all = [
      { id: 'd1', kind: 'diploma' },
      { id: 'd2', kind: 'order_registration' },
      { id: 'd3', kind: 'identity' },
    ];
    await create(profile());
    api.on(listVerificationDocuments, () => all);
    let attempts = 0;
    api.on(submitProfessionalForVerification, () => {
      attempts += 1;
      if (attempts < 3) {
        throw problem(400, 'staff.missing_document', 'Missing', { missingDocuments: ['diploma'] });
      }
      return profile({ verificationStatus: 'pending', documents: all });
    });

    (el.querySelector('.profile__submit') as HTMLButtonElement).click();
    await vi.waitFor(() => expect(attempts).toBe(3));
    await settle();

    expect(el.querySelector('.profile__status')?.textContent).toContain('Pending');
    expect(el.querySelector('.profile__error')).toBeNull();
    expect(notifications.summaries('success')).toEqual(['Profile submitted for verification.']);
    expect(notifications.summaries('error')).toEqual([]);
  });

  it('Given_AnUploadRefusedByTheServer_When_Picked_Then_TheProblemIsTranslated', async () => {
    await create(profile());
    api.on(uploadVerificationDocument, () => {
      throw problem(400, 'compliance.unsupported_file_type');
    });

    await upload('identity', new File(['x'], 'id.png', { type: 'image/png' }));

    expect(el.querySelector('.profile__error')?.textContent).toContain(ERR.compliance.unsupported_file_type);
  });

  // Erreurs de soumission qui ne sont pas une pièce déposée en attente de projection : aucune nouvelle tentative (RCT-12-04).
  it.each([
    ['a non-HTTP error', () => new Error('boom')],
    ['an HTTP error without a problem body', () => new HttpErrorResponse({ status: 503 })],
    ['another problem code', () => problem(409, 'common.conflict')],
    ['a missing document without the list', () => problem(400, 'staff.missing_document')],
    ['a missing document with an empty list', () => problem(400, 'staff.missing_document', undefined, { missingDocuments: [] })],
  ])('Given_%s_When_Submitted_Then_TheErrorIsShownWithoutRetry', async (_case: string, error: () => Error) => {
    await create(profile());
    api.on(submitProfessionalForVerification, () => {
      throw error();
    });

    (el.querySelector('.profile__submit') as HTMLButtonElement).click();
    await settle();

    expect(el.querySelector('.profile__error')).not.toBeNull();
    expect(api.paramsOf(submitProfessionalForVerification)).toHaveLength(1);
  });

  it('Given_ReferentialsFailToLoad_When_Opened_Then_TheErrorIsShownAndTheProfileStillLoads', async () => {
    await create(profile());
    api.on(listReferentials, () => {
      throw problem(500, 'common.internal');
    });
    fixture = TestBed.createComponent(ProfileComponent);
    el = fixture.nativeElement as HTMLElement;
    await settle();
    await openForm();

    expect(el.querySelector('.profile__error')?.textContent).toContain(ERR.common.internal);
    expect((el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('Awa');
  });

  it('Given_ADocumentWithoutKind_When_Opened_Then_ItIsIgnoredAndTheOthersAreMarked', async () => {
    await create(profile());
    api.on(listVerificationDocuments, () => [{ id: 'd0' }, { id: 'd1', kind: 'diploma' }]);
    fixture = TestBed.createComponent(ProfileComponent);
    el = fixture.nativeElement as HTMLElement;
    await vi.waitFor(async () => {
      await settle();
      expect(el.querySelector('[data-kind-row="diploma"] .profile__doc-done')).not.toBeNull();
    });

    expect(el.querySelectorAll('.profile__doc-done')).toHaveLength(1);
  });

  it('Given_AProfileWithoutIdentifier_When_Opened_Then_NoDocumentsAreRequested', async () => {
    // `id` est facultatif dans le contrat (`ProfessionalProfile`) : sans lui, aucun dossier à relire dans Compliance.
    await create(profile({ id: undefined }));

    expect(api.paramsOf(listVerificationDocuments)).toHaveLength(0);
    expect(el.querySelector('.profile__error')).toBeNull();
  });

  it('Given_ProfileLoadFailsWithAnotherError_When_Opened_Then_TheErrorIsShown', async () => {
    await create('none');
    api.on(getMyProfessionalProfile, () => {
      throw problem(500, 'common.internal');
    });
    fixture = TestBed.createComponent(ProfileComponent);
    el = fixture.nativeElement as HTMLElement;
    await settle();

    expect(el.querySelector('.profile__error')).not.toBeNull();
  });

  // Formulaires affichés à la demande (RCT-12-14).
  describe('on-demand forms (RCT-12-14)', () => {
    const readText = (): string => el.querySelector('.profile__summary')?.textContent ?? '';
    const firstName = (): HTMLInputElement => el.querySelector('[formControlName="firstName"]') as HTMLInputElement;
    const openButton = (): HTMLButtonElement | null => el.querySelector('.profile__open-form');
    const cancel = async (): Promise<void> => {
      (el.querySelector('.profile__cancel') as HTMLButtonElement).click();
      await settle();
    };

    it('Given_AnExistingProfile_When_Opened_Then_ValuesAreReadOnlyWithAnEditButtonAndNoInput', async () => {
      await create(profile());

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(el.querySelector('[formControlName]')).toBeNull();
      const text = readText();
      expect(text).toContain('Awa Traoré');
      expect(text).toContain('Médecin');
      expect(text).toContain('Cardiologie');
      expect(text).toContain('CI-123');
      expect(openButton()?.textContent).toContain('Edit my profile');
    });

    it('Given_EmptyOptionalValues_When_Opened_Then_ALabelReplacesThem', async () => {
      await create(profile({ orderNumber: undefined, specialtyCodes: undefined, gender: undefined, bio: undefined }));

      expect(readText().match(/Not provided/g)).toHaveLength(4);
    });

    it('Given_AGenderAndABio_When_Opened_Then_TheyAreRead', async () => {
      await create(profile({ gender: 'female', bio: 'Cardiologue' }));

      expect(readText()).toContain('Female');
      expect(readText()).toContain('Cardiologue');
      expect(readText()).not.toContain('Not provided');
    });

    it('Given_AProfessionWithoutOrder_When_Opened_Then_TheOrderNumberIsNotListed', async () => {
      await create(profile({ profession: 'nurse', orderNumber: undefined }));

      expect(readText()).not.toContain('order registration number');
    });

    it('Given_AnUnknownProfessionCode_When_Opened_Then_TheCodeIsRead', async () => {
      await create(profile({ profession: 'midwife', specialtyCodes: ['unknown'] }));

      expect(readText()).toContain('midwife');
      expect(readText()).toContain('unknown');
    });

    it('Given_TheProfileIsStillLoading_When_Opened_Then_NeitherTheReadingNorTheCreationButtonIsShown', async () => {
      await create(profile());
      api.on(getMyProfessionalProfile, () => new Promise(() => undefined));
      fixture = TestBed.createComponent(ProfileComponent);
      el = fixture.nativeElement as HTMLElement;
      await settle();

      expect(openButton()).toBeNull();
      expect(el.querySelector('.profile__empty')).toBeNull();
      expect(el.querySelector('form.profile__form')).toBeNull();
    });

    it('Given_AnExistingProfile_When_TheEditButtonIsClicked_Then_ThePrefilledFormReplacesTheReadingAndTheButtonIsHidden', async () => {
      await create(profile());

      await openForm();

      expect(firstName().value).toBe('Awa');
      expect(el.querySelector('.profile__summary')).toBeNull();
      expect(openButton()).toBeNull();
      expect(document.activeElement).toBe(firstName());
    });

    it('Given_AnOpenForm_When_Cancelled_Then_TheTypedValuesAreDiscardedAndTheFocusGoesBackToTheButton', async () => {
      await create(profile());
      await openForm();
      await type('firstName', 'Modified');
      await pick('profession', 'nurse');

      await cancel();

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(readText()).toContain('Awa Traoré');
      expect(readText()).toContain('Médecin');
      expect(document.activeElement).toBe(openButton());
      expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(0);
      await openForm();
      expect(firstName().value).toBe('Awa');
      expect(el.querySelector('[data-kind-row="order_registration"]')).not.toBeNull();
    });

    it('Given_AnOpenFormWithErrorsShown_When_CancelledAndReopened_Then_NoErrorIsShownAnymore', async () => {
      await create(profile());
      await openForm();
      await type('firstName', '');
      await submitForm();
      expect(el.querySelector('mat-error')).not.toBeNull();

      await cancel();
      await openForm();

      expect(el.querySelector('mat-error')).toBeNull();
      expect(firstName().value).toBe('Awa');
    });

    it('Given_AValidEdit_When_Saved_Then_TheFormIsClosedAndTheReadingShowsTheNewValues', async () => {
      await create(profile());
      await openForm();
      api.on(updateMyProfessionalProfile, () => profile({ firstName: 'Fanta', bio: 'Nouvelle présentation' }));
      await type('firstName', 'Fanta');

      await submitForm();

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(readText()).toContain('Fanta Traoré');
      expect(readText()).toContain('Nouvelle présentation');
      expect(el.querySelector('.profile__saved')).not.toBeNull();
      expect(notifications.summaries('success')).toEqual(['Profile saved.']);
    });

    it('Given_AServerError_When_Saved_Then_TheFormStaysOpenWithTheTypedValues', async () => {
      await create(profile());
      await openForm();
      api.on(updateMyProfessionalProfile, () => {
        throw problem(400, 'staff.invalid_referential_code');
      });
      await type('firstName', 'Fanta');

      await submitForm();

      expect(el.querySelector('form.profile__form')).not.toBeNull();
      expect(firstName().value).toBe('Fanta');
      expect(el.querySelector('.profile__error')?.textContent).toContain(ERR.staff.invalid_referential_code);
    });

    it('Given_AnInvalidForm_When_Saved_Then_TheFormStaysOpen', async () => {
      await create(profile());
      await openForm();
      await type('firstName', '');

      await submitForm();

      expect(el.querySelector('form.profile__form')).not.toBeNull();
      expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(0);
    });

    it('Given_AnOpenForm_When_TheSavedMessageWasShown_Then_OpeningAgainHidesIt', async () => {
      await create(profile());
      await openForm();
      api.on(updateMyProfessionalProfile, () => profile());
      await submitForm();
      expect(el.querySelector('.profile__saved')).not.toBeNull();

      await openForm();

      expect(el.querySelector('.profile__saved')).toBeNull();
    });

    it('Given_NoProfile_When_Opened_Then_AMessageAndACreationButtonReplaceTheReading', async () => {
      await create('none');

      expect(el.querySelector('.profile__empty')?.textContent).toContain('not created your profile');
      expect(openButton()?.textContent).toContain('Create my profile');
      expect(el.querySelector('.profile__summary')).toBeNull();
      expect(el.querySelector('form.profile__form')).toBeNull();

      await openForm();

      expect(firstName().value).toBe('');
      expect(el.querySelector('.profile__empty')).toBeNull();
      expect(openButton()).toBeNull();
    });

    it('Given_NoProfile_When_TheFormIsCancelled_Then_TheTypedValuesAreDiscardedAndTheCreationButtonIsBack', async () => {
      await create('none');
      await openForm();
      await type('firstName', 'Awa');
      await pick('profession', 'doctor');

      await cancel();

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(document.activeElement).toBe(openButton());
      await openForm();
      expect(firstName().value).toBe('');
      expect((el.querySelector('select[formControlName="profession"]') as HTMLSelectElement).value).toBe('');
    });

    it('Given_NoProfile_When_FirstSaved_Then_TheFormIsClosedAndTheProfileIsRead', async () => {
      await create('none');
      await openForm();
      api.on(updateMyProfessionalProfile, () => profile());
      await type('firstName', 'Awa');
      await type('lastName', 'Traoré');
      await pick('profession', 'doctor');
      await type('orderNumber', 'CI-123');

      await submitForm();

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(readText()).toContain('Awa Traoré');
    });

    it('Given_AProfile_When_Opened_Then_NoFileInputIsVisibleAndEachKindHasAnUploadButton', async () => {
      await create(profile());

      const inputs = Array.from(el.querySelectorAll('input[type=file]')) as HTMLInputElement[];
      expect(inputs).toHaveLength(3);
      expect(inputs.every((input) => input.hidden)).toBe(true);
      for (const kind of ['diploma', 'order_registration', 'identity']) {
        const button = el.querySelector(`[data-kind-row="${kind}"] .profile__upload`) as HTMLButtonElement;
        expect(button.textContent).toContain('Upload');
        expect(button.getAttribute('aria-label')).toContain('(required)');
      }
    });

    it('Given_ADepositedDocument_When_Opened_Then_TheButtonOffersToReplaceIt', async () => {
      await create(profile({ documents: [{ id: 'd1', kind: 'diploma' }] }));

      expect(el.querySelector('[data-kind-row="diploma"] .profile__upload')?.textContent).toContain('Replace');
      expect(el.querySelector('[data-kind-row="identity"] .profile__upload')?.textContent).toContain('Upload');
    });

    it('Given_AnUploadButton_When_Clicked_Then_TheHiddenFilePickerIsTriggered', async () => {
      await create(profile());
      const input = el.querySelector('input[type=file][data-kind="diploma"]') as HTMLInputElement;
      const click = vi.spyOn(input, 'click').mockImplementation(() => undefined);

      (el.querySelector('[data-kind-row="diploma"] .profile__upload') as HTMLButtonElement).click();

      expect(click).toHaveBeenCalledTimes(1);
    });

    it('Given_ABusyScreen_When_Uploading_Then_TheUploadButtonsAreDisabled', async () => {
      await create(profile());
      let release: () => void = () => undefined;
      api.on(uploadVerificationDocument, () => new Promise((resolve) => (release = () => resolve({ id: 'd2', kind: 'diploma' }))));
      const pending = upload('diploma', new File(['%PDF'], 'diplome.pdf', { type: 'application/pdf' }));
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect((el.querySelector('.profile__upload') as HTMLButtonElement).disabled).toBe(true);
      });

      release();
      await pending;
    });
  });

  // Présentation des écrans (RCT-12-16) : badge de statut, sévérité attendue par statut.
  it.each([
    ['draft', 'neutral'],
    ['pending', 'info'],
    ['verified', 'success'],
    ['rejected', 'danger'],
    ['suspended', 'danger'],
  ] as const)('Given_AProfileWithStatus%s_When_Opened_Then_TheStatusBadgeSeverityIs%s', async (status, severity) => {
    await create(profile({ verificationStatus: status }));

    expect(el.querySelector('.profile__status .hy-status-badge')?.getAttribute('data-severity')).toBe(severity);
  });

  it('Given_ADepositedAndAMissingDocument_When_Opened_Then_BadgesTellDepositedAndToUpload', async () => {
    await create(profile());

    const rows = el.querySelectorAll('[data-kind-row]');
    expect(rows.length).toBeGreaterThan(0);
    for (const row of Array.from(rows)) {
      const done = row.querySelector('.profile__doc-done');
      const todo = row.querySelector('.profile__doc-todo');
      expect(done === null).not.toBe(todo === null);
      expect((done ?? todo)?.querySelector('.hy-status-badge')?.getAttribute('data-severity')).toBe(done ? 'success' : 'neutral');
    }
  });
  describe('Comptes non soignants (RCT-12-17)', () => {
    const SECRETARY = [{ id: 'e-1', roles: ['secretary'] }];
    const NOTICE = 'Verification is for healthcare professionals who see patients. If you work as a secretary, at reception or in billing for an establishment, there is nothing to fill in here.';
    const notice = (): HTMLElement | null => el.querySelector('.profile__non-clinical');

    it('Given_AnyAccount_When_Opened_Then_TheInformationNoticeComesFirst', async () => {
      await create('none');

      expect(notice()?.textContent?.trim()).toBe(NOTICE);
      expect(notice()?.querySelector('.hy-notice')?.getAttribute('data-severity')).toBe('info');
      expect(el.querySelector('.profile > *:nth-child(2)')).toBe(notice());
    });

    it('Given_NonClinicalOnlyWithoutProfile_When_Opened_Then_OnlyTheNoticeIsShown', async () => {
      await create('none', { keycloak: true, memberships: SECRETARY });

      expect(notice()).not.toBeNull();
      expect(el.querySelector('.profile__open-form')).toBeNull();
      expect(el.textContent).not.toContain('Create my profile');
      expect(el.querySelector('input[type=file]')).toBeNull();
      expect(el.querySelector('.profile__hint')).toBeNull();
    });

    it('Given_NonClinicalOnlyWithAMinimalProfileWithoutProfession_When_Opened_Then_OnlyTheNoticeIsShown', async () => {
      // RCT-12-19 : le profil minimal créé à l'acceptation d'une invitation n'a pas de profession ; la profession étant
      // obligatoire à l'enregistrement, « Modifier mon profil » menait à un formulaire qui ne pouvait jamais aboutir.
      await create(profile({ profession: '', firstName: '', lastName: '', orderNumber: undefined }), { keycloak: true, memberships: SECRETARY });

      expect(notice()).not.toBeNull();
      expect(el.querySelector('.profile__open-form')).toBeNull();
      expect(el.querySelector('.profile__summary')).toBeNull();
      expect(el.querySelector('input[type=file]')).toBeNull();
      expect(el.querySelector('form.profile__form')).toBeNull();
    });

    it('Given_NonClinicalOnlyWithAProfile_When_Opened_Then_ItRemainsReadableAndEditable', async () => {
      // Profil réel (profession renseignée, ici `doctor`) : il reste consultable et modifiable.
      await create(profile(), { keycloak: true, memberships: SECRETARY });

      expect(notice()).not.toBeNull();
      expect(el.querySelector('.profile__summary')).not.toBeNull();
      expect(el.querySelector('input[type=file]')).not.toBeNull();
      await openForm();
      expect(el.querySelector('form.profile__form')).not.toBeNull();
    });

    it.each([
      ['a practitioner', { keycloak: true, memberships: [{ id: 'e-1', roles: ['practitioner'] }] }],
      ['an administrator', { keycloak: true, memberships: [{ id: 'e-1', roles: ['secretary', 'establishment_admin'] }] }],
      ['no membership', { keycloak: true, memberships: [] }],
      ['Keycloak disabled', { keycloak: false, memberships: SECRETARY }],
    ])('Given_%s_When_NoProfile_Then_TheCreationInvitationIsStillShown', async (_name, account) => {
      await create('none', account);

      expect(el.querySelector('.profile__open-form')).not.toBeNull();
    });
  });

  describe("Noms repris de l'inscription (RCT-12-18)", () => {
    const TOKEN = { givenName: 'Awa', familyName: 'Traoré' };
    const value = (name: string): string => (el.querySelector(`[formControlName="${name}"]`) as HTMLInputElement).value;

    it('Given_NoProfile_When_CreationOpened_Then_NamesComeFromTheToken', async () => {
      await create('none', TOKEN);
      await openForm();

      expect(value('firstName')).toBe('Awa');
      expect(value('lastName')).toBe('Traoré');
    });

    it('Given_AMinimalProfileWithEmptyNames_When_EditOpened_Then_NamesComeFromTheToken', async () => {
      await create(profile({ firstName: '', lastName: undefined }), TOKEN);
      await openForm();

      expect(value('firstName')).toBe('Awa');
      expect(value('lastName')).toBe('Traoré');
    });

    it('Given_SavedNames_When_EditOpened_Then_TheyAreNeverOverwritten', async () => {
      await create(profile({ firstName: 'Fanta', lastName: 'Koné' }), TOKEN);
      await openForm();

      expect(value('firstName')).toBe('Fanta');
      expect(value('lastName')).toBe('Koné');
    });

    it('Given_OnlyOneSavedName_When_EditOpened_Then_OnlyTheEmptyOneIsFilled', async () => {
      await create(profile({ firstName: 'Fanta', lastName: '' }), TOKEN);
      await openForm();

      expect(value('firstName')).toBe('Fanta');
      expect(value('lastName')).toBe('Traoré');
    });

    it('Given_ATokenWithoutNames_When_FormOpened_Then_FieldsStayEmpty', async () => {
      await create('none');
      await openForm();

      expect(value('firstName')).toBe('');
      expect(value('lastName')).toBe('');
    });

    it('Given_PrefilledNames_When_CancelledThenReopened_Then_PrefillIsDoneAgainAndNothingIsSent', async () => {
      await create(profile({ firstName: '', lastName: '' }), TOKEN);
      await openForm();
      await type('firstName', 'Autre');
      (el.querySelector('.profile__cancel') as HTMLButtonElement).click();
      await settle();

      await openForm();

      expect(value('firstName')).toBe('Awa');
      expect(value('lastName')).toBe('Traoré');
      expect(api.paramsOf(updateMyProfessionalProfile)).toHaveLength(0);
    });

    it('Given_PrefilledNames_When_Cancelled_Then_SavedEmptyValuesAreRestored', async () => {
      await create(profile({ firstName: '', lastName: '' }), TOKEN);
      await openForm();
      (el.querySelector('.profile__cancel') as HTMLButtonElement).click();
      await settle();

      expect(el.querySelector('form.profile__form')).toBeNull();
      expect(el.querySelector('.profile__summary')?.textContent).not.toContain('Awa');
    });
  });
});
