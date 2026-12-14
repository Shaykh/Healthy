import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Coverage, PatientProfile, updateMyPatientProfile } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmOptions, ConfirmService } from '@healthy/shared/ui';

import { PatientSession } from '../../core/patient-session';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { CoverageComponent } from './coverage.component';

describe('CoverageComponent (US-003 c2, RG-006, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<CoverageComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let confirmed: ConfirmOptions[];
  let accept: boolean;

  const create = async (coverages: Coverage[] | undefined): Promise<void> => {
    const current: PatientProfile = { id: 'p-1', firstName: 'Awa', lastName: 'Koné', dateOfBirth: '1990-04-02', coverages };
    api = new FakeApi().on(updateMyPatientProfile, (p: { body: { coverages: Coverage[] } }) => ({ ...current, coverages: p.body.coverages.map((c) => ({ ...c, verified: false })) }));
    notifications = new FakeNotifications();
    confirmed = [];
    accept = true;
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: ConfirmService, useValue: { confirm: (o: ConfirmOptions) => (confirmed.push(o), accept && o.accept()) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(PatientSession).setProfile(current);
    fixture = TestBed.createComponent(CoverageComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  const sentCoverages = (): Coverage[] => (api.paramsOf(updateMyPatientProfile).at(-1) as { body: { coverages: Coverage[] } }).body.coverages;

  it('Given_NoCoverage_When_Rendered_Then_TheEmptyStateAndTheAddButtonAreShown', async () => {
    await create(undefined);

    expect(screen.text('.coverage__empty')).toContain(T.coverage.empty);
    expect(screen.el.querySelector('.coverage__open-form')).not.toBeNull();
    expect(screen.el.querySelector('form')).toBeNull();
  });

  it('Given_CoveragesWithAndWithoutInsurerAndExpiry_When_Rendered_Then_EachIsShownWithTheNotVerifiedMention', async () => {
    await create([
      { kind: 'cmu', number: '123', verified: false },
      { kind: 'insurance', number: 'A-9', insurerCode: 'NSIA', validTo: '2027-06-30', verified: false },
    ]);

    const items = Array.from(screen.el.querySelectorAll('.coverage__item'));
    expect(items.length).toBe(2);
    expect(items[0].textContent).toContain(T.coverage.kinds.cmu);
    expect(items[0].querySelector('.coverage__insurer')).toBeNull();
    expect(items[0].querySelector('.coverage__valid-to')).toBeNull();
    expect(items[1].querySelector('.coverage__insurer')?.textContent).toBe('NSIA');
    expect(items[1].querySelector('.coverage__valid-to')?.textContent).toContain('2027-06-30');
    for (const item of items) {
      expect(item.querySelector('.coverage__unverified')?.textContent).toContain(T.coverage.unverified);
    }
    expect(screen.el.querySelector('.coverage__empty')).toBeNull();
  });

  it('Given_ACmuNumber_When_Adding_Then_TheCoverageIsAddedToTheExistingOnesAndNotified', async () => {
    await create([{ kind: 'insurance', number: 'A-9', insurerCode: 'NSIA', verified: false }]);

    await screen.click('.coverage__open-form');
    expect(document.activeElement).toBe(screen.el.querySelector('.coverage__form select'));
    await screen.fill('[formControlName="number"]', ' 777 ');
    await screen.submit('form');

    expect(sentCoverages()).toEqual([
      { kind: 'insurance', number: 'A-9', insurerCode: 'NSIA', verified: false },
      { kind: 'cmu', number: '777', insurerCode: undefined, validTo: undefined },
    ]);
    expect(notifications.summaries('success')).toEqual([T.coverage.added]);
    expect(screen.el.querySelector('form')).toBeNull();
    expect(screen.el.querySelectorAll('.coverage__item').length).toBe(2);
  });

  it('Given_AnInsuranceWithInsurerAndExpiry_When_Adding_Then_TheyAreSent', async () => {
    await create(undefined);

    await screen.click('.coverage__open-form');
    await screen.fill('[formControlName="kind"]', 'insurance', 'change');
    await screen.fill('[formControlName="number"]', 'B-2');
    await screen.fill('[formControlName="insurerCode"]', ' SAHAM ');
    await screen.fill('[formControlName="validTo"]', '2027-12-31');
    await screen.submit('form');

    expect(sentCoverages()).toEqual([{ kind: 'insurance', number: 'B-2', insurerCode: 'SAHAM', validTo: '2027-12-31' }]);
  });

  it('Given_AnInsuranceWithoutInsurer_When_Adding_Then_TheInsurerIsRequiredAndNothingIsSent', async () => {
    await create(undefined);

    await screen.click('.coverage__open-form');
    await screen.fill('[formControlName="kind"]', 'insurance', 'change');
    await screen.fill('[formControlName="number"]', 'B-2');
    await screen.submit('form');

    expect(screen.text('.coverage__insurer-required')).toContain(T.coverage.errors.insurerRequired);
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_NoNumber_When_Adding_Then_TheRequiredErrorIsShown', async () => {
    await create(undefined);

    await screen.click('.coverage__open-form');
    await screen.submit('form');

    expect(screen.text('mat-error')).toContain(T.form.required);
    expect(screen.el.querySelector('.coverage__insurer-required')).toBeNull();
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_TheOpenForm_When_Cancelling_Then_ItIsClosedWithoutSaving', async () => {
    await create(undefined);
    await screen.click('.coverage__open-form');

    await screen.click('.coverage__cancel');

    expect(screen.el.querySelector('form')).toBeNull();
    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_TheServerRefusesTheCoverage_When_Adding_Then_TheTranslatedErrorIsShownAndTheFormStaysOpen', async () => {
    await create(undefined);
    api.on(updateMyPatientProfile, () => {
      throw problem(400, 'patient.invalid_coverage');
    });
    await screen.click('.coverage__open-form');
    await screen.fill('[formControlName="number"]', '777');

    await screen.submit('form');

    expect(screen.text('.coverage__error')).toContain(ERR.patient.invalid_coverage);
    expect(notifications.summaries('error')).toEqual([ERR.patient.invalid_coverage]);
    expect(screen.el.querySelector('form')).not.toBeNull();
  });

  it('Given_ACoverage_When_RemovingAndConfirming_Then_ItIsRemovedFromTheProfile', async () => {
    await create([
      { kind: 'cmu', number: '123', verified: false },
      { kind: 'insurance', number: 'A-9', insurerCode: 'NSIA', verified: false },
    ]);

    await screen.click('.coverage__item:first-child .coverage__remove');

    expect(confirmed[0].danger).toBe(true);
    expect(sentCoverages()).toEqual([{ kind: 'insurance', number: 'A-9', insurerCode: 'NSIA', verified: false }]);
    expect(notifications.summaries('success')).toEqual([T.coverage.removed]);
  });

  it('Given_TheConfirmationIsDeclined_When_Removing_Then_NothingIsSent', async () => {
    await create([{ kind: 'cmu', number: '123', verified: false }]);
    accept = false;

    await screen.click('.coverage__remove');

    expect(api.paramsOf(updateMyPatientProfile)).toEqual([]);
  });

  it('Given_TheServerRefusesTheRemoval_When_Removing_Then_NoSuccessIsNotifiedAndTheErrorIsShown', async () => {
    await create([{ kind: 'cmu', number: '123', verified: false }]);
    api.on(updateMyPatientProfile, () => {
      throw problem(500, 'common.internal');
    });

    await screen.click('.coverage__remove');

    expect(notifications.summaries('success')).toEqual([]);
    expect(screen.text('.coverage__error')).toContain(ERR.common.internal);
  });
});
