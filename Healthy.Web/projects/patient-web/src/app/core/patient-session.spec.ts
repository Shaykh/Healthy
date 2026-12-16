import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getMyPatientProfile, listMyConsents, PatientProfile } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { problem } from '../testing/problem';
import { EN } from '../testing/translations';
import { DELETION_CANCELLED_SHOWN_KEY, PatientSession } from './patient-session';

describe('PatientSession (D6, D10)', () => {
  let api: FakeApi;
  let session: PatientSession;
  let current: PatientProfile | 'none' | 'error';
  let consentsComplete: boolean;
  let items: { kind: string; revokedAt?: string }[];

  beforeEach(async () => {
    localStorage.clear();
    current = { id: 'p-1', firstName: 'Awa', lastName: 'Koné', dateOfBirth: '1990-04-02' };
    consentsComplete = true;
    items = [];
    api = new FakeApi()
      .on(getMyPatientProfile, () => {
        if (current === 'none') {
          throw problem(404, 'patient.profile_not_found');
        }
        if (current === 'error') {
          throw problem(500, 'common.internal');
        }
        return current;
      })
      .on(listMyConsents, () => ({ patientId: 'p-1', consentsComplete, items }));
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN }), provideFakeApi(api)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    session = TestBed.inject(PatientSession);
  });

  afterEach(() => localStorage.clear());

  it('Given_NoProfileYet_When_Loading_Then_NotRegisteredAndConsentsAreNotRead', async () => {
    current = 'none';

    await session.ensureLoaded();

    expect(session.loaded()).toBe(true);
    expect(session.registered()).toBe(false);
    expect(session.complete()).toBe(false);
    expect(api.paramsOf(listMyConsents)).toEqual([]);
  });

  it('Given_ProfileWithoutConsents_When_Loading_Then_RegisteredButNotComplete', async () => {
    consentsComplete = false;

    await session.ensureLoaded();

    expect(session.registered()).toBe(true);
    expect(session.complete()).toBe(false);
  });

  it('Given_ProfileAndNoConsentEverGranted_When_Loading_Then_RegistrationIsNotDoneAndNoWithdrawalBanner', async () => {
    consentsComplete = false;

    await session.ensureLoaded();

    expect(session.consentsEverGranted()).toBe(false);
    expect(session.complete()).toBe(false);
    expect(session.consentsWithdrawn()).toBe(false);
  });

  it('Given_ConsentsWithdrawnAfterRegistration_When_Loading_Then_RegistrationStaysDoneAndTheWithdrawalIsFlagged', async () => {
    consentsComplete = false;
    items = [
      { kind: 'terms_of_use', revokedAt: '2026-12-14T10:00:00Z' },
      { kind: 'data_processing' },
    ];

    await session.ensureLoaded();

    expect(session.consentsEverGranted()).toBe(true);
    expect(session.complete()).toBe(true);
    expect(session.consentsWithdrawn()).toBe(true);
  });

  it('Given_OnlyOneKindEverGranted_When_Loading_Then_RegistrationIsNotDone', async () => {
    consentsComplete = false;
    items = [{ kind: 'terms_of_use' }];

    await session.ensureLoaded();

    expect(session.consentsEverGranted()).toBe(false);
  });

  it('Given_ProfileAndConsents_When_LoadingTwice_Then_CompleteAndReadOnce', async () => {
    await session.ensureLoaded();
    await session.ensureLoaded();

    expect(session.complete()).toBe(true);
    expect(api.paramsOf(getMyPatientProfile).length).toBe(1);
  });

  it('Given_ServerError_When_Loading_Then_TheTranslatedErrorIsKeptAndTheScreenIsNotBlocked', async () => {
    current = 'error';

    await session.ensureLoaded();

    expect(session.loadError()).toContain('unexpected server error');
    expect(session.loaded()).toBe(true);
  });

  it('Given_AProfileChange_When_Refreshing_Then_TheStateIsReadAgain', async () => {
    await session.ensureLoaded();
    current = 'none';

    await session.refresh();

    expect(session.registered()).toBe(false);
    expect(session.loadError()).toBeNull();
  });

  it('Given_ASavedProfile_When_SettingIt_Then_TheStateFollows', () => {
    session.setProfile({ id: 'p-2' });

    expect(session.profile()?.id).toBe('p-2');
  });

  it('Given_ANewCancellationDate_When_Loading_Then_TheNoticeIsShownOnceForThatDate', async () => {
    current = { id: 'p-1', deletionCancelledAt: '2026-12-14T10:00:00Z' };

    await session.ensureLoaded();

    expect(session.cancelledAt()).toBe('2026-12-14T10:00:00Z');
    expect(localStorage.getItem(DELETION_CANCELLED_SHOWN_KEY)).toBe('2026-12-14T10:00:00Z');

    session.dismissCancelled();
    expect(session.cancelledAt()).toBeNull();

    await session.refresh();
    expect(session.cancelledAt()).toBeNull();
  });

  it('Given_ALaterCancellationDate_When_Loading_Then_TheNoticeIsShownAgain', async () => {
    localStorage.setItem(DELETION_CANCELLED_SHOWN_KEY, '2026-12-01T10:00:00Z');
    current = { id: 'p-1', deletionCancelledAt: '2026-12-14T10:00:00Z' };

    await session.ensureLoaded();

    expect(session.cancelledAt()).toBe('2026-12-14T10:00:00Z');
  });

  it('Given_NoCancellation_When_Loading_Then_NoNotice', async () => {
    current = { id: 'p-1', deletionCancelledAt: null };

    await session.ensureLoaded();

    expect(session.cancelledAt()).toBeNull();
  });
});
