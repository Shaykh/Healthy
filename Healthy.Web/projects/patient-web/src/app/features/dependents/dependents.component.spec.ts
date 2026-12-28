import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { addDependent, addDependentGuardian, listMyDependents, PatientProfile, removeDependent, updateDependent } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmOptions, ConfirmService } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, SHARED, T } from '../../testing/translations';
import { BookingPeople } from '../../core/booking-people';
import { DependentsComponent } from './dependents.component';

const CHILD: PatientProfile = {
  id: 'd-1',
  firstName: 'Kofi',
  lastName: 'Koné',
  dateOfBirth: '2018-05-12',
  gender: 'male',
  relationship: 'child',
  legalRepresentative: true,
};
const PARENT: PatientProfile = { id: 'd-2', firstName: 'Mariam', lastName: 'Koné', dateOfBirth: '1950-01-01', relationship: 'parent', legalRepresentative: false };

describe('DependentsComponent (US-004, RG-004, D3, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<DependentsComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let confirmed: ConfirmOptions[];
  let accept: boolean;
  let list: PatientProfile[];

  const create = async (initial: PatientProfile[], listError?: () => never, focusId?: string): Promise<void> => {
    list = initial;
    api = new FakeApi()
      .on(listMyDependents, () => {
        if (listError) {
          listError();
        }
        return list;
      })
      .on(addDependent, () => CHILD)
      .on(updateDependent, () => CHILD)
      .on(addDependentGuardian, () => CHILD)
      .on(removeDependent, () => undefined);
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
    if (focusId) {
      TestBed.inject(BookingPeople).focusDependentId = focusId;
    }
    fixture = TestBed.createComponent(DependentsComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  const fillIdentity = async (): Promise<void> => {
    await screen.fill('[formControlName="lastName"]', ' Koné ');
    await screen.fill('[formControlName="firstName"]', 'Kofi');
    await screen.fill('[formControlName="dateOfBirth"]', '2018-05-12');
  };

  it('Given_NoDependent_When_Rendered_Then_TheEmptyStateAndTheAddButtonAreShownWithoutForm', async () => {
    await create([]);

    expect(screen.text('.dependents__empty')).toContain(T.dependents.empty);
    expect(screen.el.querySelector('.dependents__open-add')).not.toBeNull();
    expect(screen.el.querySelector('form')).toBeNull();
  });

  it('Given_ALegalRepresentationAndACarerRole_When_Rendered_Then_RelationAndRoleAreShownAndOnlyTheLegalRepresentativeCanEdit', async () => {
    await create([CHILD, PARENT]);

    const items = Array.from(screen.el.querySelectorAll('.dependents__item'));
    expect(items[0].querySelector('.dependents__name')?.textContent).toContain('Kofi Koné');
    expect(items[0].querySelector('.dependents__relationship')?.textContent).toBe(T.dependents.relationships.child);
    expect(items[0].querySelector('.dependents__role')?.textContent).toContain(T.dependents.roles.legal);
    expect(items[0].querySelector('.dependents__edit')).not.toBeNull();
    expect(items[0].querySelector('.dependents__guardian')).not.toBeNull();
    expect(items[1].querySelector('.dependents__relationship')?.textContent).toBe(T.dependents.relationships.parent);
    expect(items[1].querySelector('.dependents__role')?.textContent).toContain(T.dependents.roles.carer);
    expect(items[1].querySelector('.dependents__edit')).toBeNull();
    expect(items[1].querySelector('.dependents__guardian')).toBeNull();
    expect(items[1].querySelector('.dependents__remove')).not.toBeNull();
  });

  it('Given_TheListCannotBeRead_When_Rendered_Then_TheTranslatedErrorIsShown', async () => {
    await create([], () => {
      throw problem(503, 'gateway.upstream_unavailable');
    });

    expect(screen.text('.dependents__error')).toContain(ERR.gateway.upstream_unavailable);
  });

  it('Given_TheAddButton_When_Clicked_Then_TheFormOpensAtTheFirstFieldAndRequiredFieldsAreMarked', async () => {
    await create([]);

    await screen.click('.dependents__open-add');

    expect(screen.text('.dependents__form-title')).toBe(T.dependents.addTitle);
    expect(document.activeElement).toBe(screen.el.querySelector('.dependents__form input'));
    expect(screen.text('.dependents__hint')).toContain('asterisk');
    expect(screen.el.querySelector('.dependents__empty')).toBeNull();
    await screen.submit('form');
    expect(screen.el.querySelectorAll('mat-error').length).toBe(3);
    expect(api.paramsOf(addDependent)).toEqual([]);
  });

  it('Given_AChildAsLegalRepresentative_When_Adding_Then_TheDependentIsCreatedWithAnIdempotencyKeyTheListReloadsAndSuccessIsNotified', async () => {
    await create([]);
    await screen.click('.dependents__open-add');

    await fillIdentity();
    await screen.fill('[formControlName="gender"]', 'male', 'change');
    list = [CHILD];
    await screen.submit('form');

    const call = api.paramsOf(addDependent)[0] as { 'Idempotency-Key': string; body: unknown };
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(call.body).toEqual({
      firstName: 'Kofi',
      lastName: 'Koné',
      dateOfBirth: '2018-05-12',
      gender: 'male',
      relationship: 'child',
      legalRepresentative: true,
    });
    expect(notifications.summaries('success')).toEqual([T.dependents.added]);
    expect(screen.el.querySelector('form')).toBeNull();
    expect(screen.el.querySelectorAll('.dependents__item').length).toBe(1);
  });

  it('Given_AnElderlyParentAsCarer_When_Adding_Then_TheRelationAndTheCarerRoleAreSent', async () => {
    await create([]);
    await screen.click('.dependents__open-add');

    await fillIdentity();
    await screen.fill('[formControlName="relationship"]', 'parent', 'change');
    await screen.check('[formControlName="legalRepresentative"]', false);
    await screen.submit('form');

    const body = (api.paramsOf(addDependent)[0] as { body: Record<string, unknown> }).body;
    expect(body['relationship']).toBe('parent');
    expect(body['legalRepresentative']).toBe(false);
    expect(body['gender']).toBeUndefined();
  });

  it('Given_TheOpenForm_When_Cancelling_Then_ItIsClosedAndTheFocusReturnsToTheAddButton', async () => {
    await create([]);
    await screen.click('.dependents__open-add');

    await screen.click('.dependents__cancel');

    expect(screen.el.querySelector('form')).toBeNull();
    expect(document.activeElement).toBe(screen.el.querySelector('.dependents__open-add'));
  });

  it('Given_ADependent_When_Editing_Then_TheFormIsPrefilledAndTheUpdateIsSentForThatDependent', async () => {
    await create([CHILD]);

    await screen.click('.dependents__edit');
    expect(screen.text('.dependents__form-title')).toBe(T.dependents.editTitle);
    expect((screen.el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('Kofi');
    expect((screen.el.querySelector('[formControlName="relationship"]') as HTMLSelectElement).value).toBe('child');
    await screen.fill('[formControlName="relationship"]', 'other', 'change');
    await screen.submit('form');

    expect(api.paramsOf(updateDependent)).toEqual([
      {
        dependentId: 'd-1',
        body: { firstName: 'Kofi', lastName: 'Koné', dateOfBirth: '2018-05-12', gender: 'male', relationship: 'other', legalRepresentative: true },
      },
    ]);
    expect(notifications.summaries('success')).toEqual([T.dependents.updated]);
  });

  it('Given_ADependentWithoutDetails_When_Removing_Then_TheConfirmationIsStillAsked', async () => {
    await create([{ id: 'd-3' }]);

    await screen.click('.dependents__remove');
    expect(confirmed.length).toBe(1);
  });

  it('Given_ALegalRepresentativeWithFewFields_When_Editing_Then_TheFormIsEmptyButOpen', async () => {
    await create([{ id: 'd-3', legalRepresentative: true }]);

    await screen.click('.dependents__edit');

    expect((screen.el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('');
  });

  it('Given_ADependent_When_RemovingAndConfirming_Then_TheLinkIsRemovedTheListReloadsAndSuccessIsNotified', async () => {
    await create([CHILD, PARENT]);
    list = [CHILD];

    await screen.click('.dependents__item:last-child .dependents__remove');

    expect(confirmed[0].message).toContain('Mariam Koné');
    expect(confirmed[0].danger).toBe(true);
    expect(api.paramsOf(removeDependent)).toEqual([{ dependentId: 'd-2' }]);
    expect(screen.el.querySelectorAll('.dependents__item').length).toBe(1);
    expect(notifications.summaries('success')).toEqual([T.dependents.removed]);
  });

  it('Given_TheConfirmationIsDeclined_When_Removing_Then_NothingIsSent', async () => {
    await create([CHILD]);
    accept = false;

    await screen.click('.dependents__remove');

    expect(api.paramsOf(removeDependent)).toEqual([]);
  });

  it('Given_TheLastLegalRepresentativeOfAMinor_When_Removing_Then_TheTranslatedRefusalIsShownAndTheDependentStays', async () => {
    await create([CHILD]);
    api.on(removeDependent, () => {
      throw problem(409, 'patient.last_legal_representative');
    });

    await screen.click('.dependents__remove');

    expect(screen.text('.dependents__error')).toContain(ERR.patient.last_legal_representative);
    expect(notifications.summaries('error')).toEqual([ERR.patient.last_legal_representative]);
    expect(notifications.summaries('success')).toEqual([]);
    expect(screen.el.querySelectorAll('.dependents__item').length).toBe(1);
  });

  it('Given_ALegalRepresentative_When_AddingASecondGuardianByPhone_Then_ThePhoneAndTheNatureAreSent', async () => {
    await create([CHILD]);

    await screen.click('.dependents__guardian');
    expect(document.activeElement).toBe(screen.el.querySelector('.dependents__guardian-form input'));
    await screen.fill('[formControlName="phone"]', '+2250700000002');
    await screen.submit('.dependents__guardian-form');

    const call = api.paramsOf(addDependentGuardian)[0] as { dependentId: string; 'Idempotency-Key': string; body: unknown };
    expect(call.dependentId).toBe('d-1');
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(call.body).toEqual({ phone: '+2250700000002', legalRepresentative: true });
    expect(notifications.summaries('success')).toEqual([T.dependents.guardianAdded]);
    expect(screen.el.querySelector('.dependents__guardian-form')).toBeNull();
  });

  it('Given_ACarerNature_When_AddingASecondGuardian_Then_LegalRepresentativeIsFalse', async () => {
    await create([CHILD]);
    await screen.click('.dependents__guardian');

    await screen.fill('[formControlName="phone"]', '+2250700000002');
    await screen.fill('.dependents__guardian-form select', 'false', 'change');
    await screen.submit('.dependents__guardian-form');

    expect((api.paramsOf(addDependentGuardian)[0] as { body: { legalRepresentative: boolean } }).body.legalRepresentative).toBe(false);
  });

  it('Given_AMissingOrMalformedPhone_When_AddingAGuardian_Then_TheFieldErrorIsShownAndNothingIsSent', async () => {
    await create([CHILD]);
    await screen.click('.dependents__guardian');

    await screen.submit('.dependents__guardian-form');
    expect(screen.text('.dependents__guardian-form mat-error')).toContain(T.form.required);

    await screen.fill('[formControlName="phone"]', '0700000002');
    await screen.submit('.dependents__guardian-form');
    expect(screen.text('.dependents__guardian-form mat-error')).toContain(T.form.invalidPhone);
    expect(api.paramsOf(addDependentGuardian)).toEqual([]);
  });

  it('Given_AThirdGuardian_When_Adding_Then_TheLimitRefusalIsTranslated', async () => {
    await create([CHILD]);
    api.on(addDependentGuardian, () => {
      throw problem(409, 'patient.guardian_limit_reached');
    });
    await screen.click('.dependents__guardian');

    await screen.fill('[formControlName="phone"]', '+2250700000003');
    await screen.submit('.dependents__guardian-form');

    expect(screen.text('.dependents__error')).toContain(ERR.patient.guardian_limit_reached);
    expect(screen.el.querySelector('.dependents__guardian-form')).not.toBeNull();
  });

  it('Given_APhoneWithoutAccount_When_Adding_Then_TheAnswerIsTheGenericNotFoundMessageWithoutRevealingAnything', async () => {
    await create([CHILD]);
    api.on(addDependentGuardian, () => {
      // Code réel du serveur (réponse indistinguable, D3) ; ANO-13-004 : il est traduit, sans le `detail` anglais.
      throw problem(404, 'access.out_of_scope');
    });
    await screen.click('.dependents__guardian');

    await screen.fill('[formControlName="phone"]', '+2250700000099');
    await screen.submit('.dependents__guardian-form');

    expect(screen.text('.dependents__error')).toContain(SHARED.errors.access.out_of_scope);
    expect(screen.text('.dependents__error')).not.toContain('+2250700000099');
  });

  it('Given_TheGuardianForm_When_CancellingOrSwitchingToAnotherForm_Then_OnlyOneFormIsOpen', async () => {
    await create([CHILD]);

    await screen.click('.dependents__guardian');
    await screen.click('.dependents__guardian-cancel');
    expect(screen.el.querySelector('.dependents__guardian-form')).toBeNull();

    await screen.click('.dependents__guardian');
    await screen.click('.dependents__open-add');
    expect(screen.el.querySelector('.dependents__guardian-form')).toBeNull();
    expect(screen.el.querySelector('.dependents__form')).not.toBeNull();

    await screen.click('.dependents__guardian');
    expect(screen.el.querySelector('.dependents__guardian-form')).not.toBeNull();
    expect(screen.text('.dependents__form-title')).toBe(T.dependents.guardianTitle);
  });

  it('Given_ARefusedAddition_When_OpeningTheFormAgain_Then_ThePreviousErrorIsCleared', async () => {
    await create([CHILD]);
    api.on(addDependent, () => {
      throw problem(400, 'common.validation');
    });
    await screen.click('.dependents__open-add');
    await fillIdentity();
    await screen.submit('form');
    expect(screen.el.querySelector('.dependents__error')).not.toBeNull();

    await screen.click('.dependents__cancel');
    await screen.click('.dependents__open-add');

    expect(screen.el.querySelector('.dependents__error')).toBeNull();
  });

  describe('EVO-13-001 : détail et second responsable', () => {
    const WITH_TWO: PatientProfile = {
      ...CHILD,
      guardians: [
        { firstName: 'Awa', lastName: 'Koné', legalRepresentative: true, self: true },
        { firstName: 'Issa', lastName: 'Traoré', legalRepresentative: false, self: false },
      ],
    };
    const WITH_ONE: PatientProfile = { ...CHILD, guardians: [{ firstName: 'Awa', lastName: 'Koné', legalRepresentative: true, self: true }] };

    it('Given_ADependentWithTwoGuardians_When_Rendered_Then_AddGuardianIsDisabledWithTheReason', async () => {
      await create([WITH_TWO]);

      const button = screen.el.querySelector('.dependents__guardian') as HTMLButtonElement;
      const help = screen.el.querySelector('.dependents__guardian-help') as HTMLElement;
      expect(button.disabled).toBe(true);
      expect(help.textContent?.trim()).toBe(T.dependents.guardianLimitReached);
      expect(button.getAttribute('aria-describedby')).toBe(help.id);
    });

    it('Given_ADependentWithOneGuardian_When_Rendered_Then_AddGuardianIsEnabled', async () => {
      await create([WITH_ONE]);

      expect((screen.el.querySelector('.dependents__guardian') as HTMLButtonElement).disabled).toBe(false);
      expect(screen.el.querySelector('.dependents__guardian-help')).toBeNull();
    });

    it('Given_ADependent_When_OpeningTheDetail_Then_IdentityRelationshipAndGuardiansWithRolesAreShown', async () => {
      await create([WITH_TWO]);
      const toggle = screen.el.querySelector('.dependents__detail-toggle') as HTMLElement;
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(screen.el.querySelector('.dependents__detail')).toBeNull();

      await screen.click('.dependents__detail-toggle');

      expect(toggle.getAttribute('aria-expanded')).toBe('true');
      const detail = screen.el.querySelector('.dependents__detail') as HTMLElement;
      expect(toggle.getAttribute('aria-controls')).toBe(detail.id);
      expect(detail.getAttribute('role')).toBe('region');
      const text = detail.textContent ?? '';
      expect(text).toContain('Kofi');
      expect(text).toContain('Koné');
      expect(text).toContain('2018-05-12');
      expect(text).toContain(T.profile.gender.male);
      expect(text).toContain(T.dependents.relationships.child);
      expect(text).toContain(T.dependents.roles.legal);
      const guardians = Array.from(detail.querySelectorAll('.dependents__detail-guardian')).map((g) => g.textContent?.replace(/\s+/g, ' ').trim());
      expect(guardians).toHaveLength(2);
      expect(guardians[0]).toContain(T.dependents.guardianYou);
      expect(guardians[0]).toContain(T.dependents.roles.legal);
      expect(guardians[1]).toContain('Issa Traoré');
      expect(guardians[1]).toContain(T.dependents.roles.carer);
    });

    it('Given_TheDetail_When_Closed_Then_FocusReturnsToTheTrigger', async () => {
      await create([WITH_TWO]);
      const toggle = screen.el.querySelector('.dependents__detail-toggle') as HTMLElement;
      await screen.click('.dependents__detail-toggle');

      await screen.click('.dependents__detail-close');

      expect(screen.el.querySelector('.dependents__detail')).toBeNull();
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(document.activeElement).toBe(toggle);
    });

    it('Given_AnOpenDetail_When_TheTriggerIsPressedAgain_Then_TheDetailIsCollapsed', async () => {
      await create([{ ...PARENT, guardians: [] }]);
      await screen.click('.dependents__detail-toggle');
      expect(screen.text('.dependents__detail')).toContain(T.profile.fields.genderUnset);

      await screen.click('.dependents__detail-toggle');

      expect(screen.el.querySelector('.dependents__detail')).toBeNull();
    });

    it('Given_ADependentWithoutGuardianList_When_OpeningTheDetail_Then_NoGuardianListIsShown', async () => {
      await create([CHILD]);

      await screen.click('.dependents__detail-toggle');

      expect(screen.el.querySelector('.dependents__detail-guardian')).toBeNull();
    });
  });

  it('Given_ARefusedBookingForMyChild_When_Arriving_Then_TheirFormIsOpenedOnce', async () => {
    await create([CHILD, PARENT], undefined, 'd-1');

    expect((screen.el.querySelector('[formControlName="firstName"]') as HTMLInputElement).value).toBe('Kofi');
    expect(TestBed.inject(BookingPeople).focusDependentId).toBeNull();
  });

  it('Given_ARefusedBookingForARelativeICareFor_When_Arriving_Then_TheirDetailSaysOnlyALegalRepresentativeCanEdit', async () => {
    await create([CHILD, PARENT], undefined, 'd-2');

    expect(screen.el.querySelector('.dependents__form')).toBeNull();
    expect(screen.text('#dependents-detail-d-2')).toContain('Mariam');
    expect(screen.text('.dependents__carer')).toContain(T.appointments.refusal.carer);
  });
});
