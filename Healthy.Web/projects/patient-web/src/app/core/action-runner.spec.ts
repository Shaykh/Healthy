import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeNotifications, provideFakeNotifications } from '../testing/notifications';
import { problem } from '../testing/problem';
import { ERR, EN } from '../testing/translations';
import { ActionRunner } from './action-runner';

describe('ActionRunner', () => {
  let notifications: FakeNotifications;
  let runner: ActionRunner;
  const state = { busy: signal(false), error: signal<string | null>('old') };

  beforeEach(async () => {
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN }), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    runner = TestBed.inject(ActionRunner);
  });

  it('Given_ASuccessfulAction_When_Running_Then_TrueTheErrorIsClearedAndTheScreenIsFreed', async () => {
    expect(await runner.run(state, () => Promise.resolve())).toBe(true);

    expect(state.error()).toBeNull();
    expect(state.busy()).toBe(false);
  });

  it('Given_AStableErrorCode_When_Running_Then_TheTranslatedMessageIsShownOnScreenAndInANotification', async () => {
    const ok = await runner.run(state, () => Promise.reject(problem(409, 'patient.phone_already_used')));

    expect(ok).toBe(false);
    expect(state.error()).toBe(ERR.patient.phone_already_used);
    expect(notifications.summaries('error')).toEqual([ERR.patient.phone_already_used]);
    expect(state.busy()).toBe(false);
  });

  it('Given_AClientSideRefusal_When_Failing_Then_SameDisplayAsAServerRefusal', () => {
    runner.fail(state, 'Too young');

    expect(state.error()).toBe('Too young');
    expect(notifications.summaries('error')).toEqual(['Too young']);
  });
});
