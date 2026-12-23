import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { createAvailabilityRule, deleteAvailabilityRule, listAvailabilityRules, updateAvailabilityRule } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmService } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { ActRef, AgendaReferences } from '../agenda-references';
import { AvailabilityRulesComponent } from './availability-rules.component';

const E = '11111111-1111-4111-8111-111111111111';
const ACTS: ActRef[] = [
  { id: 'act-30', label: 'Consultation', professionalId: 'p1', durationMinutes: 30, onlineBooking: true },
  { id: 'act-45', label: 'Bilan', professionalId: 'p1', durationMinutes: 45, onlineBooking: true },
  { id: 'act-other', label: 'Autre praticien', professionalId: 'p2', durationMinutes: 30, onlineBooking: true },
];
const RULE = {
  id: 'r1', establishmentId: E, professionalId: 'p1', siteId: 's1', weekday: 1, startTime: '08:00', endTime: '12:00',
  actIds: ['act-30'], onlineBooking: true, validFrom: '2026-12-01',
};

describe('AvailabilityRulesComponent (US-039, D9)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<AvailabilityRulesComponent>;
  let ui: ScreenHarness;
  let notifications: FakeNotifications;
  let rules: unknown[];

  const open = async (options: { canManage?: boolean; available?: boolean } = {}): Promise<void> => {
    rules = [RULE, { ...RULE, id: 'r2', validFrom: undefined, weekday: 3, startTime: '14:00', endTime: '17:00', onlineBooking: false, actIds: ['act-30', 'act-45'], validTo: '2027-03-31' }];
    api = new FakeApi()
      .on(listAvailabilityRules, () => rules)
      .on(createAvailabilityRule, () => ({ ...RULE, id: 'r3' }))
      .on(updateAvailabilityRule, () => RULE)
      .on(deleteAvailabilityRule, () => undefined);
    notifications = new FakeNotifications();
    const available = options.available ?? true;
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: ConfirmService, useValue: { confirm: (o: { accept: () => void }) => o.accept() } },
        {
          provide: AgendaReferences,
          useValue: {
            sites: signal(available ? [{ id: 's1', name: 'Cabinet Plateau' }, { id: 's2', name: 'Clinique Cocody' }] : []),
            acts: signal(available ? ACTS : []),
            available: signal(available),
            siteNames: signal({ s1: 'Cabinet Plateau', s2: 'Clinique Cocody' }),
          },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(E);
    fixture = TestBed.createComponent(AvailabilityRulesComponent);
    fixture.componentRef.setInput('professionalId', 'p1');
    fixture.componentRef.setInput('canManage', options.canManage ?? true);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  const fillRule = async (values: Record<string, string>): Promise<void> => {
    await ui.click('.rules__open-form');
    for (const [name, value] of Object.entries(values)) {
      await ui.fill(`form.rules__form [formControlName="${name}"]`, value, name === 'weekday' || name === 'siteId' ? 'change' : 'input');
    }
  };
  const tickAct = (id: string): Promise<void> => ui.check(`form.rules__form input[data-act="${id}"]`, true);

  it('Given_Rules_When_Opened_Then_EachRowShowsDayHoursSiteActsAndOnlineBookingInWords', async () => {
    await open();

    expect(api.paramsOf(listAvailabilityRules)).toEqual([{ 'X-Establishment-Id': E, professionalId: 'p1' }]);
    const rows = ui.el.querySelectorAll('.rules__row');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Monday');
    expect(rows[0].textContent).toContain('08:00');
    expect(rows[0].textContent).toContain('12:00');
    expect(rows[0].textContent).toContain('Cabinet Plateau');
    expect(rows[0].textContent).toContain('Consultation');
    expect(rows[0].textContent).toContain(T.agenda.rules.online);
    expect(rows[1].textContent).toContain(T.agenda.rules.offline);
    expect(rows[1].textContent).toContain('Bilan');
  });

  it('Given_NoRule_When_Opened_Then_ATranslatedEmptyStateIsShown', async () => {
    await open();
    rules.length = 0;
    fixture.componentRef.setInput('professionalId', 'p1b');
    await ui.settle();

    expect(ui.text('.rules__empty')).toContain(T.agenda.rules.empty);
  });

  it('Given_AValidForm_When_Created_Then_TheRuleIsSentWithAnIdempotencyKeyAndTheListReloaded', async () => {
    await open();

    await fillRule({ weekday: '2', startTime: '09:00', endTime: '13:00', siteId: 's2', validFrom: '2026-12-28' });
    await tickAct('act-30');
    await ui.submit('form.rules__form');

    const [call] = api.paramsOf(createAvailabilityRule) as { 'X-Establishment-Id': string; 'Idempotency-Key': string; body: unknown }[];
    expect(call['X-Establishment-Id']).toBe(E);
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(call.body).toEqual({
      professionalId: 'p1', weekday: 2, startTime: '09:00', endTime: '13:00', siteId: 's2', actIds: ['act-30'], onlineBooking: true, validFrom: '2026-12-28',
    });
    expect(api.paramsOf(listAvailabilityRules)).toHaveLength(2);
    expect(notifications.summaries('success')).toEqual([T.agenda.rules.created]);
    expect(ui.el.querySelector('form.rules__form')).toBeNull();
  });

  it('Given_AnEndBeforeTheStart_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillRule({ weekday: '2', startTime: '13:00', endTime: '09:00', siteId: 's2' });
    await tickAct('act-30');
    await ui.submit('form.rules__form');

    expect(api.paramsOf(createAvailabilityRule)).toEqual([]);
    expect(ui.text('.rules__form-error')).toContain(T.agenda.rules.errors.timeOrder);
  });

  it('Given_NoActTicked_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillRule({ weekday: '2', startTime: '09:00', endTime: '13:00', siteId: 's2' });
    await ui.submit('form.rules__form');

    expect(api.paramsOf(createAvailabilityRule)).toEqual([]);
    expect(ui.text('.rules__form-error')).toContain(T.agenda.rules.errors.acts);
  });

  it('Given_AnOverlapRefusal_When_Created_Then_TheConflictsAreListedWithoutAnyOtherEstablishmentIdentity', async () => {
    await open();
    api.on(createAvailabilityRule, () => {
      throw problem(409, 'appointment.availability_overlap', undefined, {
        conflicts: [
          { weekday: 2, startTime: '08:00', endTime: '10:00', sameEstablishment: true },
          { weekday: 2, startTime: '12:00', endTime: '14:00', sameEstablishment: false },
        ],
      });
    });

    await fillRule({ weekday: '2', startTime: '09:00', endTime: '13:00', siteId: 's2' });
    await tickAct('act-30');
    await ui.submit('form.rules__form');

    expect(ui.text('.rules__error')).toContain(ERR.appointment.availability_overlap);
    const conflicts = Array.from(ui.el.querySelectorAll('.rules__conflict')).map((c) => c.textContent ?? '');
    expect(conflicts).toHaveLength(2);
    expect(conflicts[0]).toContain('Tuesday');
    expect(conflicts[0]).toContain('08:00');
    expect(conflicts[0]).toContain(T.agenda.rules.conflictSame);
    expect(conflicts[1]).toContain(T.agenda.rules.conflictOther);
    expect(notifications.summaries('error')).toHaveLength(1);
    // Le formulaire reste ouvert pour corriger.
    expect(ui.el.querySelector('form.rules__form')).not.toBeNull();
  });

  it('Given_ARule_When_Edited_Then_TheFormIsPrefilledAndTheRuleUpdated', async () => {
    await open();

    await ui.click('.rules__row .rules__edit');
    expect((ui.el.querySelector('[formControlName="startTime"]') as HTMLInputElement).value).toBe('08:00');
    expect((ui.el.querySelector('input[data-act="act-30"]') as HTMLInputElement).checked).toBe(true);
    await ui.fill('form.rules__form [formControlName="endTime"]', '11:00');
    await ui.submit('form.rules__form');

    const [call] = api.paramsOf(updateAvailabilityRule) as { ruleId: string; body: { endTime: string } }[];
    expect(call.ruleId).toBe('r1');
    expect(call.body.endTime).toBe('11:00');
    expect(notifications.summaries('success')).toEqual([T.agenda.rules.updated]);
  });

  it('Given_ARule_When_DeletedAndConfirmed_Then_ItIsRemovedAndTheListReloaded', async () => {
    await open();

    await ui.click('.rules__row .rules__delete');

    expect((api.paramsOf(deleteAvailabilityRule) as { ruleId: string }[]).map((p) => p.ruleId)).toEqual(['r1']);
    expect(notifications.summaries('success')).toEqual([T.agenda.rules.deleted]);
    expect(api.paramsOf(listAvailabilityRules)).toHaveLength(2);
  });

  it('Given_ADeleteRefusal_When_Deleted_Then_TheTranslatedErrorIsVisible', async () => {
    await open();
    api.on(deleteAvailabilityRule, () => {
      throw problem(404, 'appointment.availability_rule_not_found');
    });

    await ui.click('.rules__row .rules__delete');

    expect(ui.text('.rules__error')).toContain(ERR.appointment.availability_rule_not_found);
  });

  it('Given_ReadOnlyAccess_When_Opened_Then_NoManagementActionIsOffered', async () => {
    await open({ canManage: false });

    expect(ui.el.querySelectorAll('.rules__row')).toHaveLength(2);
    expect(ui.el.querySelector('.rules__open-form')).toBeNull();
    expect(ui.el.querySelector('.rules__edit')).toBeNull();
    expect(ui.el.querySelector('.rules__delete')).toBeNull();
  });

  it('Given_ReferencesNotReadable_When_Opened_Then_ANoticeExplainsAndCreationIsNotOffered', async () => {
    await open({ available: false });

    expect(ui.text('.rules__references-notice')).toContain(T.agenda.referencesUnavailable);
    expect(ui.el.querySelector('.rules__open-form')).toBeNull();
  });

  it('Given_OnlyTheActsOfThePractitioner_When_TheFormIsOpened_Then_OtherPractitionersActsAreNotOffered', async () => {
    await open();

    await ui.click('.rules__open-form');

    const offered = Array.from(ui.el.querySelectorAll('input[data-act]')).map((i) => i.getAttribute('data-act'));
    expect(offered).toEqual(['act-30', 'act-45']);
  });

  it('Given_ARuleWithOnlyAValidityEnd_When_EditedAndSaved_Then_TheValidityEndIsKept', async () => {
    await open();

    await ui.click('.rules__row:nth-child(2) .rules__edit');
    expect((ui.el.querySelector('[formControlName="validFrom"]') as HTMLInputElement).value).toBe('');
    await ui.submit('form.rules__form');

    const [call] = api.paramsOf(updateAvailabilityRule) as { body: { validFrom?: string; validTo?: string } }[];
    expect(call.body.validTo).toBe('2027-03-31');
    expect(call.body.validFrom).toBeUndefined();
  });

  it('Given_AnActTicked_When_Unticked_Then_ItIsNotSent', async () => {
    await open();

    await fillRule({ weekday: '2', siteId: 's2' });
    await tickAct('act-30');
    await tickAct('act-45');
    await ui.check('form.rules__form input[data-act="act-30"]', false);
    await ui.submit('form.rules__form');

    expect((api.paramsOf(createAvailabilityRule) as { body: { actIds: string[] } }[])[0].body.actIds).toEqual(['act-45']);
  });

  it('Given_NoSite_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillRule({ weekday: '2' });
    await tickAct('act-30');
    await ui.submit('form.rules__form');

    expect(api.paramsOf(createAvailabilityRule)).toEqual([]);
    expect(ui.text('.rules__form-error')).toContain(T.agenda.rules.errors.site);
  });

  it('Given_TheFormIsCancelled_When_Reopened_Then_ItStartsBlank', async () => {
    await open();
    await fillRule({ weekday: '5', siteId: 's2' });

    await ui.click('.rules__cancel');
    await ui.click('.rules__open-form');

    expect((ui.el.querySelector('[formControlName="weekday"]') as HTMLSelectElement).value).toBe('1');
  });

  describe('sans établissement actif', () => {
    const call = (name: 'submit' | 'remove', ...args: unknown[]): Promise<void> =>
      (fixture.componentInstance as unknown as Record<string, (...a: unknown[]) => Promise<void>>)[name](...args);

    it('Given_NoActiveEstablishment_When_Submitted_Then_NothingIsSent', async () => {
      await open();
      await fillRule({ weekday: '2', siteId: 's2' });
      await tickAct('act-30');
      TestBed.inject(ActiveEstablishmentService).set(null);
      await ui.settle();

      await call('submit');

      expect(api.paramsOf(createAvailabilityRule)).toEqual([]);
      expect(ui.el.querySelectorAll('.rules__row')).toHaveLength(0);
    });

    it('Given_NoActiveEstablishment_When_Removed_Then_NothingIsSent', async () => {
      await open();
      const rule = (rules as { id: string }[])[0];
      TestBed.inject(ActiveEstablishmentService).set(null);
      await ui.settle();

      await call('remove', rule);

      expect(api.paramsOf(deleteAvailabilityRule)).toEqual([]);
    });
  });
});
