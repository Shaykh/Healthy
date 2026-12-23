import { TestBed } from '@angular/core/testing';

import { getAgendaResources } from '@healthy/shared/api';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { AgendaReferences } from './agenda-references';

const RESPONSE = {
  sites: [{ id: 's1', name: 'Cabinet Plateau' }],
  practitioners: [{ professionalId: 'p1', displayName: 'Dr Awa' }],
  acts: [{ id: 'a1', professionalId: 'p1', label: 'Consultation', durationMinutes: 30, onlineBooking: true }],
};

describe('AgendaReferences (D9, getAgendaResources)', () => {
  const create = (handler: () => unknown): { references: AgendaReferences; api: FakeApi } => {
    const api = new FakeApi().on(getAgendaResources, handler);
    TestBed.configureTestingModule({ providers: [provideFakeApi(api)] });
    return { references: TestBed.inject(AgendaReferences), api };
  };

  it('Given_AnEstablishment_When_Loaded_Then_TheRouteIsReadAndDisplayNamesBecomeNames', async () => {
    const { references, api } = create(() => RESPONSE);

    await references.load('e1');

    expect(api.paramsOf(getAgendaResources)).toEqual([{ 'X-Establishment-Id': 'e1' }]);
    expect(references.available()).toBe(true);
    expect(references.siteNames()).toEqual({ s1: 'Cabinet Plateau' });
    expect(references.practitionerNames()).toEqual({ p1: 'Dr Awa' });
    expect(references.acts()).toEqual(RESPONSE.acts);
  });

  it('Given_AFailure_When_Loaded_Then_TheListsAreEmptyAndNotAvailable', async () => {
    const { references } = create(() => {
      throw problem(403, 'appointment.agenda_not_allowed');
    });

    await references.load('e1');

    expect(references.available()).toBe(false);
    expect(references.sites()).toEqual([]);
    expect(references.practitioners()).toEqual([]);
  });

  it('Given_NoActiveEstablishment_When_Loaded_Then_NothingIsReadAndTheListsAreCleared', async () => {
    const { references, api } = create(() => RESPONSE);
    await references.load('e1');

    await references.load(null);

    expect(api.paramsOf(getAgendaResources)).toHaveLength(1);
    expect(references.sites()).toEqual([]);
    expect(references.acts()).toEqual([]);
  });
});
