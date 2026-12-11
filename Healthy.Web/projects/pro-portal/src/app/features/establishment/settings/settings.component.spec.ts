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

  /** Ouvre le formulaire des paramètres (bouton « Modifier les paramètres », RCT-12-14). */
  const openForm = (): Promise<void> => ui.click('.settings__open-form');

  it('Given_Settings_When_Opened_Then_ValuesAndVersionAreShown', async () => {
    await openForm();
    expect((ui.el.querySelector('[formControlName="minimumNoticeHours"]') as HTMLInputElement).value).toBe('2');
    expect((ui.el.querySelector('[formControlName="reminders"]') as HTMLInputElement).value).toBe('D-1@18:00, PT2H');
    expect(ui.text('.settings__version')).toContain('3');
  });

  it('Given_100HoursOfNotice_When_Saved_Then_BlockedByTheLocalBound', async () => {
    await openForm();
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
    await openForm();
    await ui.fill(`[formControlName="${name}"]`, value);
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
  });

  it('Given_AnInvalidReminder_When_Saved_Then_BlockedWithAMessage', async () => {
    await openForm();
    await ui.fill('[formControlName="reminders"]', 'D-1@25:00');
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
    expect(ui.el.querySelector('.settings__reminders-error')).not.toBeNull();
  });

  it('Given_SixReminders_When_Saved_Then_Blocked', async () => {
    await openForm();
    await ui.fill('[formControlName="reminders"]', 'PT1H, PT2H, PT3H, PT4H, PT5H, PT6H');
    await ui.submit('form.settings__form');

    expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
  });

  it('Given_ValidValues_When_Saved_Then_SentAndTheNewVersionIsShown', async () => {
    await openForm();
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
    await openForm();
    api.on(updateEstablishmentSettings, () => {
      throw problem(400, 'directory.setting_out_of_bounds');
    });

    await ui.submit('form.settings__form');

    expect(ui.text('.settings__error')).toContain(ERR.directory.setting_out_of_bounds);
    expect(notifications.summaries('error')[0]).toContain(ERR.directory.setting_out_of_bounds);
  });

  it('Given_NoReminders_When_Saved_Then_AnEmptyListIsSent', async () => {
    await openForm();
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

  // Formulaire affiché à la demande (RCT-12-14).
  describe('on-demand form (RCT-12-14)', () => {
    const readText = (): string => ui.text('.settings__summary');
    const horizon = (): HTMLInputElement => ui.el.querySelector('[formControlName="bookingHorizonDays"]') as HTMLInputElement;

    it('Given_Settings_When_Opened_Then_TheValuesInForceAreReadWithoutInputAndAnEditButton', () => {
      expect(ui.el.querySelector('form.settings__form')).toBeNull();
      expect(ui.el.querySelector('[formControlName]')).toBeNull();
      const text = readText();
      expect(text).toContain('60');
      expect(text).toContain('Yes');
      expect(text).toContain('20 %');
      expect(text).toContain('D-1@18:00, PT2H');
      expect(ui.text('.settings__version')).toContain('3');
      expect(ui.text('.settings__open-form')).toContain('Edit the settings');
    });

    it('Given_NoReminderAndNoOnSitePayment_When_Opened_Then_LabelsReplaceTheEmptyValues', async () => {
      api.on(getEstablishmentSettings, () => ({ ...settings, reminders: [], onSitePaymentAllowed: false }));
      TestBed.inject(ActiveEstablishmentService).set(null);
      await ui.settle();
      TestBed.inject(ActiveEstablishmentService).set(ID);
      await ui.settle();

      expect(readText()).toContain('No');
      expect(readText()).toContain('None');
    });

    it('Given_TheEditButton_When_Clicked_Then_ThePrefilledFormReplacesTheReadingAndTheButtonIsHidden', async () => {
      await openForm();

      expect(horizon().value).toBe('60');
      expect(ui.el.querySelector('.settings__summary')).toBeNull();
      expect(ui.el.querySelector('.settings__open-form')).toBeNull();
      expect(document.activeElement).toBe(horizon());
    });

    it('Given_AnOpenForm_When_Cancelled_Then_TheInputIsDiscardedAndTheFocusGoesBackToTheButton', async () => {
      await openForm();
      await ui.fill('[formControlName="bookingHorizonDays"]', '100');
      await ui.fill('[formControlName="reminders"]', 'D-1@25:00');
      await ui.submit('form.settings__form');
      expect(ui.el.querySelector('.settings__reminders-error')).not.toBeNull();

      await ui.click('.settings__cancel');

      expect(ui.el.querySelector('form.settings__form')).toBeNull();
      expect(readText()).toContain('60');
      expect(document.activeElement).toBe(ui.el.querySelector('.settings__open-form'));
      expect(api.paramsOf(updateEstablishmentSettings)).toHaveLength(0);
      await openForm();
      expect(horizon().value).toBe('60');
      expect((ui.el.querySelector('[formControlName="reminders"]') as HTMLInputElement).value).toBe('D-1@18:00, PT2H');
      expect(ui.el.querySelector('.settings__reminders-error')).toBeNull();
    });

    it('Given_ValidValues_When_Saved_Then_TheFormIsClosedAndTheReadingShowsTheNewVersion', async () => {
      api.on(updateEstablishmentSettings, () => ({ ...settings, bookingHorizonDays: 90, version: 4 }));
      await openForm();
      await ui.fill('[formControlName="bookingHorizonDays"]', '90');

      await ui.submit('form.settings__form');

      expect(ui.el.querySelector('form.settings__form')).toBeNull();
      expect(readText()).toContain('90');
      expect(ui.text('.settings__version')).toContain('4');
      expect(ui.el.querySelector('.settings__saved')).not.toBeNull();
    });

    it('Given_ASavedMessage_When_TheFormIsOpenedAgain_Then_TheMessageIsHidden', async () => {
      api.on(updateEstablishmentSettings, () => settings);
      await openForm();
      await ui.submit('form.settings__form');
      expect(ui.el.querySelector('.settings__saved')).not.toBeNull();

      await openForm();

      expect(ui.el.querySelector('.settings__saved')).toBeNull();
    });

    it('Given_AServerError_When_Saved_Then_TheFormStaysOpenWithTheInput', async () => {
      api.on(updateEstablishmentSettings, () => {
        throw problem(400, 'directory.setting_out_of_bounds');
      });
      await openForm();
      await ui.fill('[formControlName="bookingHorizonDays"]', '90');

      await ui.submit('form.settings__form');

      expect(ui.el.querySelector('form.settings__form')).not.toBeNull();
      expect(horizon().value).toBe('90');
    });

    it('Given_AnInvalidValue_When_Saved_Then_TheFormStaysOpen', async () => {
      await openForm();
      await ui.fill('[formControlName="bookingHorizonDays"]', '6');

      await ui.submit('form.settings__form');

      expect(ui.el.querySelector('form.settings__form')).not.toBeNull();
    });

    it('Given_SettingsThatCannotBeLoaded_When_Opened_Then_NoEditButtonIsOffered', async () => {
      api.on(getEstablishmentSettings, () => {
        throw problem(500, 'common.internal');
      });
      fixture = TestBed.createComponent(SettingsComponent);
      ui = new ScreenHarness(fixture);
      await ui.settle();

      expect(ui.el.querySelector('.settings__open-form')).toBeNull();
      expect(ui.el.querySelector('.settings__error')).not.toBeNull();
    });
  });
});
