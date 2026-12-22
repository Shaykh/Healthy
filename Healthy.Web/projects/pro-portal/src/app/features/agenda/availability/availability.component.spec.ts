import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getAgenda, listAvailabilityRules } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, T } from '../../../testing/translations';
import { AgendaReferences } from '../agenda-references';
import { AgendaScope } from '../agenda-scope';
import { AvailabilityComponent } from './availability.component';

const E = '11111111-1111-4111-8111-111111111111';

describe('AvailabilityComponent (US-039, US-040, D9)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<AvailabilityComponent>;
  let ui: ScreenHarness;

  const open = async (scope: { ownOnly: boolean; ownId: string | null; canManage?: boolean }): Promise<void> => {
    api = new FakeApi()
      .on(listAvailabilityRules, () => [])
      .on(getAgenda, () => ({ from: '', to: '', availability: [], blocks: [], appointments: [] }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(new FakeNotifications()),
        {
          provide: AgendaScope,
          useValue: { canRead: signal(true), canManage: signal(scope.canManage ?? true), ownOnly: signal(scope.ownOnly), ownProfessionalId: signal(scope.ownId) },
        },
        {
          provide: AgendaReferences,
          useValue: {
            sites: signal([]),
            acts: signal([]),
            practitioners: signal([{ id: 'p1', name: 'Dr Awa' }, { id: 'p2', name: 'Dr Koffi' }]),
            available: signal(true),
            siteNames: signal({}),
            load: () => Promise.resolve(),
          },
        },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(E);
    fixture = TestBed.createComponent(AvailabilityComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  it('Given_APractitioner_When_Opened_Then_HisOwnRulesAndBlocksAreShownWithoutAPractitionerChoice', async () => {
    await open({ ownOnly: true, ownId: 'p1' });

    expect(ui.el.querySelector('select.availability__practitioner')).toBeNull();
    expect((api.paramsOf(listAvailabilityRules) as { professionalId: string }[]).map((p) => p.professionalId)).toEqual(['p1']);
    expect(ui.el.querySelector('hy-blocks')).not.toBeNull();
  });

  it('Given_ASecretary_When_Opened_Then_ThePractitionerIsToBeChosenFirst', async () => {
    await open({ ownOnly: false, ownId: null });

    expect(ui.el.querySelector('hy-availability-rules')).toBeNull();
    expect(ui.text('.availability__choose')).toContain(T.agenda.choosePractitioner);
  });

  it('Given_ASecretary_When_APractitionerIsChosen_Then_HisRulesAreLoaded', async () => {
    await open({ ownOnly: false, ownId: null });

    await ui.fill('select.availability__practitioner', 'p2', 'change');

    expect((api.paramsOf(listAvailabilityRules) as { professionalId: string }[]).map((p) => p.professionalId)).toEqual(['p2']);
  });

  it('Given_APractitionerWithoutIdentifierInTheToken_When_Opened_Then_AMessageExplainsIt', async () => {
    await open({ ownOnly: true, ownId: null });

    expect(ui.text('.availability__no-id')).toContain(T.agenda.noProfessionalId);
  });
});
