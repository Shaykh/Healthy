import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getEstablishmentSettings, updateEstablishmentSettings } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR } from '../../../testing/translations';
import { SettingsComponent } from './settings.component';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';

let notifications: FakeNotifications;

const ID = '11111111-1111-4111-8111-111111111111';
const settings = {
  bookingHorizonDays: 60,
  minimumNoticeHours: 2,
  freeCancellationHours: 24,
  onSitePaymentAllowed: true,
  depositPercent: 20,
  reminders: ['D-1@18:00', 'PT2H'],
  version: 3,
  effectiveFrom: '2026-12-01T08:00:00Z',
};

describe('SettingsComponent (US-019, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<SettingsComponent>;
  let ui: ScreenHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    api = new FakeApi().on(getEstablishmentSettings, () => settings);
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(ID);
    fixture = TestBed.createComponent(SettingsComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  });

  afterEach(() => sessionStorage.clear());

  it('Given_Settings_When_Opened_Then_ValuesAndVersionAreShown', () => {
    expect((ui.el.querySelector('[formControlName="minimumNoticeHours"]') as HTMLInputElement).value).toBe('2');
    expect((ui.el.querySelector('[formControlName="reminders"]') as HTMLInputElement).value).toBe('D-1@18:00, PT2H');
    expect(ui.text('.settings__version')).toContain('3');
  });

  it('Given_100HoursOfNotice_When_Saved_Then_BlockedByTheLocalBound', async () => {
    await ui.fill('[formControlName="minimumNoticeHours"]', '100');
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
    expect(ui.el.querySelectorAll('mat-error').length).toBeGreaterThanOrEqual(1);
  });

  it.each([
    ['bookingHorizonDays', '6'],
    ['bookingHorizonDays', '181'],
    ['freeCancellationHours', '73'],
    ['depositPercent', '101'],
    ['depositPercent', '-1'],
  ])('Given_%s_At_%s_When_Saved_Then_Blocked', async (name, value) => {
    await ui.fill(`[formControlName="${name}"]`, value);
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
  });

  it('Given_AnInvalidReminder_When_Saved_Then_BlockedWithAMessage', async () => {
    await ui.fill('[formControlName="reminders"]', 'D-1@25:00');
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
    expect(ui.el.querySelector('.settings__reminders-error')).not.toBeNull();
  });

  it('Given_SixReminders_When_Saved_Then_Blocked', async () => {
    await ui.fill('[formControlName="reminders"]', 'PT1H, PT2H, PT3H, PT4H, PT5H, PT6H');
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
  });

  it('Given_ValidValues_When_Saved_Then_SentAndTheNewVersionIsShown', async () => {
    api.on(updateEstablishmentSettings, () => ({ ...settings, minimumNoticeHours: 48, version: 4 }));
    await ui.fill('[formControlName="minimumNoticeHours"]', '48');
    await ui.fill('[formControlName="reminders"]', 'PT30M');

    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)[0]).toEqual({
      establishmentId: ID,
      'X-Establishment-Id': ID,
      body: {
        bookingHorizonDays: 60,
        minimumNoticeHours: 48,
        freeCancellationHours: 24,
        onSitePaymentAllowed: true,
        depositPercent: 20,
        reminders: ['PT30M'],
      },
    });
    expect(ui.text('.settings__version')).toContain('4');
    expect(ui.el.querySelector('.settings__saved')).not.toBeNull();
    expect(notifications.summaries('success')).toEqual(['Settings saved: a new version is in force.']);
  });

  it('Given_AServerRefusal_When_Saved_Then_TheCodeIsTranslated', async () => {
    api.on(updateEstablishmentSettings, () => {
      throw problem(400, 'directory.setting_out_of_bounds');
    });

    await ui.submit('form.settings__form');

    expect(ui.text('.settings__error')).toContain(ERR.directory.setting_out_of_bounds);
    expect(notifications.summaries('error')[0]).toContain(ERR.directory.setting_out_of_bounds);
  });

  it('Given_NoReminders_When_Saved_Then_AnEmptyListIsSent', async () => {
    api.on(updateEstablishmentSettings, () => settings);
    await ui.fill('[formControlName="reminders"]', '  ');

    await ui.submit('form.settings__form');

    expect((api.paramsOf(updateEstablishmentSettings)[0] as { body: { reminders: string[] } }).body.reminders).toEqual([]);
  });

  it('Given_NoActiveEstablishment_When_Opened_Then_NothingIsLoaded', async () => {
    const calls = api.calls.length;
    TestBed.inject(ActiveEstablishmentService).set(null);
    await ui.settle();

    expect(api.calls.length).toBe(calls);
  });
});
