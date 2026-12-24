import { getMyNotificationPreferences, updateMyNotificationPreferences } from '@healthy/shared/api';

import { openScreen, patientApi, Screen } from '../../testing/appointments';
import { FakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { ERR, T } from '../../testing/translations';
import { PreferencesComponent } from './preferences.component';

const ROUTES = [{ path: 'preferences', component: PreferencesComponent }];

describe('PreferencesComponent (US-045, RG-049)', () => {
  let api: FakeApi;

  const api0 = (): FakeApi =>
    patientApi()
      .on(getMyNotificationPreferences, () => ({ reminders: true, email: true }))
      .on(updateMyNotificationPreferences, (p: { body: unknown }) => p.body);

  const open = async (fake: FakeApi = api0()): Promise<Screen> => {
    api = fake;
    return openScreen(api, ROUTES, '/preferences');
  };
  const box = (screen: Screen, name: string) => screen.ui.el.querySelector(`.preferences__${name}`) as HTMLInputElement;

  it('Given_Preferences_When_Opened_Then_MandatorySmsAreCheckedAndCannotBeDisabled', async () => {
    const screen = await open();

    const mandatory = Array.from(screen.ui.el.querySelectorAll<HTMLInputElement>('.preferences__mandatory input'));
    expect(mandatory).toHaveLength(3);
    expect(mandatory.every((i) => i.checked && i.disabled)).toBe(true);
    expect(screen.ui.text('.preferences__mandatory')).toContain(T.preferences.mandatoryHint);
    expect(box(screen, 'reminders').checked).toBe(true);
    // La préférence e-mail est sans effet (D11) : elle n'est pas proposée.
    expect(box(screen, 'email')).toBeNull();
    expect(screen.ui.el.querySelector('.preferences__email-hint')).toBeNull();
  });

  it('Given_RemindersDisabled_When_Saved_Then_TheChoiceIsSent', async () => {
    const screen = await open();

    await screen.ui.check('.preferences__reminders', false);
    await screen.ui.submit('.preferences__form');

    expect(api.paramsOf(updateMyNotificationPreferences)).toEqual([{ body: { reminders: false, email: true } }]);
    expect(screen.notifications.summaries('success')).toContain(T.preferences.saved);
  });

  it.each([true, false])('Given_EmailPreference_%s_When_Saved_Then_TheValueReadFromTheServerIsSentUnchanged', async (email) => {
    const screen = await open(api0().on(getMyNotificationPreferences, () => ({ reminders: true, email })));

    await screen.ui.submit('.preferences__form');

    expect(api.paramsOf(updateMyNotificationPreferences)).toEqual([{ body: { reminders: true, email } }]);
  });

  it('Given_Failures_When_ReadingThenSaving_Then_TranslatedErrors', async () => {
    let fail = true;
    const screen = await open(
      api0()
        .on(getMyNotificationPreferences, () => {
          if (fail) {
            fail = false;
            throw problem(503, 'gateway.upstream_unavailable');
          }
          return { reminders: false, email: false };
        })
        .on(updateMyNotificationPreferences, () => {
          throw problem(400, 'notification.invalid_preferences');
        }),
    );

    expect(screen.ui.text('.preferences__error')).toContain(ERR.gateway.upstream_unavailable);
    expect(screen.ui.el.querySelector('.preferences__form')).toBeNull();
    await screen.ui.click('.preferences__retry');
    await screen.ui.submit('.preferences__form');

    expect(screen.ui.text('.preferences__error')).toContain(ERR.notification.invalid_preferences);
  });
});
