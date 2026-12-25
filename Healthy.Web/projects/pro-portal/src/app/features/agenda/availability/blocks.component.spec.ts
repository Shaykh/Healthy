import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { blockSlots, getAgenda, unblockSlots } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmService } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR, T } from '../../../testing/translations';
import { BlocksComponent } from './blocks.component';

const E = '11111111-1111-4111-8111-111111111111';
const BLOCK = { id: 'b1', establishmentId: E, professionalId: 'p1', from: '2026-12-28T08:00:00Z', to: '2026-12-28T12:00:00Z', reason: 'Formation' };

describe('BlocksComponent (US-040, RG-045, D9)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<BlocksComponent>;
  let ui: ScreenHarness;
  let notifications: FakeNotifications;

  const open = async (canManage = true): Promise<void> => {
    api = new FakeApi()
      .on(getAgenda, () => ({ from: '', to: '', availability: [], appointments: [], blocks: [BLOCK] }))
      .on(blockSlots, () => BLOCK)
      .on(unblockSlots, () => undefined);
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: ConfirmService, useValue: { confirm: (o: { accept: () => void }) => o.accept() } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(E);
    fixture = TestBed.createComponent(BlocksComponent);
    fixture.componentRef.setInput('professionalId', 'p1');
    fixture.componentRef.setInput('canManage', canManage);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  const fillBlock = async (values: Record<string, string>): Promise<void> => {
    await ui.click('.blocks__open-form');
    for (const [name, value] of Object.entries(values)) {
      await ui.fill(`form.blocks__form [formControlName="${name}"]`, value);
    }
  };

  it('Given_Blocks_When_Opened_Then_TheyAreListedFromTheAgendaWindowOfThePractitioner', async () => {
    await open();

    const [call] = api.paramsOf(getAgenda) as { professionalIds: string[]; from: string; to: string }[];
    expect(call.professionalIds).toEqual(['p1']);
    expect(Date.parse(call.to) - Date.parse(call.from)).toBe(42 * 86_400_000);
    const rows = ui.el.querySelectorAll('.blocks__row');
    expect(rows).toHaveLength(1);
    expect(rows[0].textContent).toContain('08:00');
    expect(rows[0].textContent).toContain('Formation');
  });

  it('Given_NoBlock_When_Opened_Then_ATranslatedEmptyStateIsShown', async () => {
    await open();
    api.on(getAgenda, () => ({ from: '', to: '', availability: [], appointments: [], blocks: [] }));
    fixture.componentRef.setInput('professionalId', 'p2');
    await ui.settle();

    expect(ui.text('.blocks__empty')).toContain(T.agenda.blocks.empty);
  });

  it('Given_AValidBlock_When_Created_Then_ItIsSentWithAnIdempotencyKeyAndTheListReloaded', async () => {
    await open();

    await fillBlock({ fromDate: '2026-12-30', fromTime: '08:00', toDate: '2026-12-30', toTime: '10:00', reason: 'Congé' });
    await ui.submit('form.blocks__form');

    const [call] = api.paramsOf(blockSlots) as { 'Idempotency-Key': string; body: unknown }[];
    expect(call['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(call.body).toEqual({ professionalId: 'p1', from: '2026-12-30T08:00:00.000Z', to: '2026-12-30T10:00:00.000Z', reason: 'Congé' });
    expect(notifications.summaries('success')).toEqual([T.agenda.blocks.created]);
    expect(api.paramsOf(getAgenda)).toHaveLength(2);
  });

  it('Given_AnEndNotAfterTheStart_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillBlock({ fromDate: '2026-12-30', fromTime: '10:00', toDate: '2026-12-30', toTime: '10:00' });
    await ui.submit('form.blocks__form');

    expect(api.paramsOf(blockSlots)).toEqual([]);
    expect(ui.text('.blocks__form-error')).toContain(T.agenda.blocks.errors.order);
  });

  it('Given_AppointmentsInThePeriod_When_Blocked_Then_TheRefusalListsThemWithoutBlocking', async () => {
    await open();
    api.on(blockSlots, () => {
      throw problem(409, 'appointment.block_has_appointments', undefined, {
        appointments: [{ id: 'a1', start: '2026-12-30T08:30:00Z' }, { id: 'a2', start: '2026-12-30T09:00:00Z' }],
      });
    });

    await fillBlock({ fromDate: '2026-12-30', fromTime: '08:00', toDate: '2026-12-30', toTime: '10:00' });
    await ui.submit('form.blocks__form');

    expect(ui.text('.blocks__error')).toContain(ERR.appointment.block_has_appointments);
    const appointments = Array.from(ui.el.querySelectorAll('.blocks__appointment')).map((a) => a.textContent ?? '');
    expect(appointments).toHaveLength(2);
    expect(appointments[0]).toContain('08:30');
    expect(appointments[1]).toContain('09:00');
  });

  it('Given_ARefusalWithAppointments_When_Listed_Then_EachLeadsToTheAppointmentInTheAgenda', async () => {
    await open();
    api.on(blockSlots, () => {
      throw problem(409, 'appointment.block_has_appointments', undefined, { appointments: [{ id: 'a1', start: '2026-12-30T08:30:00Z' }] });
    });

    await fillBlock({ fromDate: '2026-12-30', fromTime: '08:00', toDate: '2026-12-30', toTime: '10:00' });
    await ui.submit('form.blocks__form');

    expect(ui.el.querySelector('.blocks__appointment a')?.getAttribute('href')).toBe('/agenda?date=2026-12-30&appointment=a1');
  });

  it('Given_AnOverlappingBlock_When_Blocked_Then_TheTranslatedRefusalIsShown', async () => {
    await open();
    api.on(blockSlots, () => {
      throw problem(409, 'appointment.block_overlap');
    });

    await fillBlock({ fromDate: '2026-12-28', fromTime: '09:00', toDate: '2026-12-28', toTime: '10:00' });
    await ui.submit('form.blocks__form');

    expect(ui.text('.blocks__error')).toContain(ERR.appointment.block_overlap);
  });

  it('Given_ABlock_When_LiftedAndConfirmed_Then_ItIsRemovedAndTheListReloaded', async () => {
    await open();

    await ui.click('.blocks__row .blocks__lift');

    expect((api.paramsOf(unblockSlots) as { blockId: string }[]).map((p) => p.blockId)).toEqual(['b1']);
    expect(notifications.summaries('success')).toEqual([T.agenda.blocks.lifted]);
    expect(api.paramsOf(getAgenda)).toHaveLength(2);
  });

  it('Given_AnUnknownBlock_When_Lifted_Then_TheTranslatedErrorIsVisibleAndNothingIsReloaded', async () => {
    await open();
    api.on(unblockSlots, () => {
      throw problem(404, 'appointment.block_not_found');
    });

    await ui.click('.blocks__row .blocks__lift');

    expect(ui.text('.blocks__error')).toContain(ERR.appointment.block_not_found);
    expect(api.paramsOf(getAgenda)).toHaveLength(1);
  });

  it('Given_ReadOnlyAccess_When_Opened_Then_NoAddOrLiftAction', async () => {
    await open(false);

    expect(ui.el.querySelectorAll('.blocks__row')).toHaveLength(1);
    expect(ui.el.querySelector('.blocks__open-form')).toBeNull();
    expect(ui.el.querySelector('.blocks__lift')).toBeNull();
  });

  it('Given_AnEmptyDate_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillBlock({ fromDate: '', toDate: '2026-12-30' });
    await ui.submit('form.blocks__form');

    expect(api.paramsOf(blockSlots)).toEqual([]);
    expect(ui.text('.blocks__form-error')).toContain(T.agenda.blocks.errors.order);
  });

  it('Given_AnEmptyEndDate_When_Submitted_Then_BlockedLocallyWithAMessage', async () => {
    await open();

    await fillBlock({ fromDate: '2026-12-30', toDate: '' });
    await ui.submit('form.blocks__form');

    expect(api.paramsOf(blockSlots)).toEqual([]);
    expect(ui.text('.blocks__form-error')).toContain(T.agenda.blocks.errors.order);
  });

  it('Given_BlocksInReverseOrder_When_Listed_Then_TheyAreSortedByStart', async () => {
    await open();
    api.on(getAgenda, () => ({
      from: '', to: '', availability: [], appointments: [],
      blocks: [{ ...BLOCK, id: 'late', from: '2026-12-30T10:00:00Z', to: '2026-12-30T11:00:00Z', reason: 'Tard' }, { ...BLOCK, id: 'early', from: '2026-12-29T10:00:00Z', to: '2026-12-29T11:00:00Z', reason: undefined }],
    }));
    fixture.componentRef.setInput('professionalId', 'p2');
    await ui.settle();

    const rows = Array.from(ui.el.querySelectorAll('.blocks__row'));
    expect(rows).toHaveLength(2);
    expect(rows[0].querySelector('.blocks__reason')).toBeNull();
    expect(rows[1].textContent).toContain('Tard');
  });

  describe('sans établissement actif', () => {
    const call = (name: 'submit' | 'lift', ...args: unknown[]): Promise<void> =>
      (fixture.componentInstance as unknown as Record<string, (...a: unknown[]) => Promise<void>>)[name](...args);

    it('Given_NoActiveEstablishment_When_Submitted_Then_NothingIsSent', async () => {
      await open();
      await fillBlock({ fromDate: '2026-12-30', toDate: '2026-12-30' });
      TestBed.inject(ActiveEstablishmentService).set(null);
      await ui.settle();

      await call('submit');

      expect(api.paramsOf(blockSlots)).toEqual([]);
      expect(ui.el.querySelectorAll('.blocks__row')).toHaveLength(0);
    });

    it('Given_NoActiveEstablishment_When_Lifted_Then_NothingIsSent', async () => {
      await open();
      TestBed.inject(ActiveEstablishmentService).set(null);
      await ui.settle();

      await call('lift', BLOCK);

      expect(api.paramsOf(unblockSlots)).toEqual([]);
    });
  });
});
