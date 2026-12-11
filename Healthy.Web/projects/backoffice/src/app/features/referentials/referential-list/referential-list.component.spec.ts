import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { ReferentialItem } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import { ReferentialsService, type ReferentialKind } from '../referentials.service';
import { ReferentialListComponent } from './referential-list.component';

class FakeReferentials {
  items: ReferentialItem[] = [];
  readonly listed: ReferentialKind[] = [];
  readonly upserted: [ReferentialKind, ReferentialItem][] = [];
  failOn: 'list' | 'upsert' | null = null;

  list(kind: ReferentialKind): Promise<ReferentialItem[]> {
    this.listed.push(kind);
    return this.failOn === 'list' ? Promise.reject(new Error('x')) : Promise.resolve(this.items);
  }
  upsert(kind: ReferentialKind, item: ReferentialItem): Promise<void> {
    if (this.failOn === 'upsert') {
      return Promise.reject(new Error('x'));
    }
    this.upserted.push([kind, item]);
    return Promise.resolve();
  }
}

class FakeNotifications {
  readonly added: NotificationMessage[] = [];
  add(message: NotificationMessage): void {
    this.added.push(message);
  }
}

const EN = {
  ...HTTP_ERROR_EN,
  referentials: {
    title: 'Referentials',
    kindLabel: 'Referential',
    kinds: { specialties: 'Specialties', professions: 'Professions', communes: 'Communes', neighbourhoods: 'Neighbourhoods' },
    columns: { code: 'Code', label: 'Label', parentCode: 'Parent', requiresOrder: 'Order', active: 'Active', actions: 'Actions' },
    empty: 'No entry',
    activate: 'Activate',
    deactivate: 'Deactivate',
    edit: 'Edit',
    add: 'Add an entry',
    save: 'Save',
    cancel: 'Cancel',
    saved: 'Entry saved',
    required: 'Required',
    errorTitle: 'Referentials',
    form: { code: 'Code', label: 'Label', parentCode: 'Parent code', requiresOrder: 'Registered with an Order', active: 'Active' },
  },
};

describe('ReferentialListComponent', () => {
  let api: FakeReferentials;
  let notifications: FakeNotifications;
  let component: ReferentialListComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<ReferentialListComponent>>;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: ReferentialsService, useValue: api },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(ReferentialListComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    api = new FakeReferentials();
    notifications = new FakeNotifications();
  });

  it('Given_Component_When_Created_Then_LoadsSpecialtiesFirst', async () => {
    api.items = [{ code: 'cardio', label: 'Cardiologie', active: true }];

    const el = await create();

    expect(api.listed).toEqual(['specialties']);
    expect(el.querySelectorAll('[data-testid="referential-row"]').length).toBe(1);
  });

  it('Given_EmptyReferential_When_Rendered_Then_ShowsEmptyState', async () => {
    const el = await create();

    expect(el.querySelector('[data-testid="referential-empty"]')).not.toBeNull();
  });

  it('Given_OtherKind_When_Selected_Then_ReloadsThatKind', async () => {
    await create();

    await component.selectKind('communes');
    await fixture.whenStable();

    expect(api.listed).toEqual(['specialties', 'communes']);
    expect(component.kind()).toBe('communes');
  });

  it('Given_ListFailure_When_Loaded_Then_ErrorNotifiedAndListEmpty', async () => {
    api.failOn = 'list';

    await create();

    expect(notifications.added[0].severity).toBe('error');
    expect(component.items()).toEqual([]);
  });

  it('Given_ActiveEntry_When_Deactivated_Then_UpsertsInactiveAndReloads', async () => {
    api.items = [{ code: 'cardio', label: 'Cardiologie', active: true }];
    const el = await create();

    (el.querySelector('[data-testid="toggle-active"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.upserted).toEqual([['specialties', { code: 'cardio', label: 'Cardiologie', active: false }]]);
    expect(api.listed.length).toBe(2);
  });

  it('Given_InactiveEntry_When_Activated_Then_UpsertsActive', async () => {
    api.items = [{ code: 'old', label: 'Ancien', active: false }];
    await create();

    await component.toggleActive(api.items[0]);

    expect(api.upserted[0][1].active).toBe(true);
  });

  it('Given_Form_When_AddingProfession_Then_SendsRequiresOrderRegistration', async () => {
    await create();
    await component.selectKind('professions');
    component.startAdd();

    component.form.setValue({ code: 'nurse', label: 'Infirmier', parentCode: '', requiresOrderRegistration: false, active: true });
    await component.save();

    expect(api.upserted).toEqual([
      ['professions', { code: 'nurse', label: 'Infirmier', active: true, requiresOrderRegistration: false }],
    ]);
    expect(notifications.added[0].severity).toBe('success');
    expect(component.editing()).toBe(false);
  });

  it('Given_ChildEntry_When_Saved_Then_SendsParentCodeOnly', async () => {
    await create();
    await component.selectKind('neighbourhoods');
    component.startAdd();

    component.form.setValue({ code: 'riviera', label: 'Riviera', parentCode: 'cocody', requiresOrderRegistration: false, active: true });
    await component.save();

    expect(api.upserted).toEqual([['neighbourhoods', { code: 'riviera', label: 'Riviera', active: true, parentCode: 'cocody' }]]);
  });

  it('Given_InvalidForm_When_Saved_Then_BlockedAndNothingSent', async () => {
    await create();
    component.startAdd();

    await component.save();

    expect(api.upserted).toEqual([]);
    expect(component.form.controls.code.touched).toBe(true);
  });

  it('Given_Entry_When_Edit_Then_FormIsFilledAndCodeLocked', async () => {
    await create();
    component.startEdit({ code: 'cardio', label: 'Cardiologie', active: true, parentCode: 'x' });

    expect(component.form.getRawValue().label).toBe('Cardiologie');
    expect(component.form.controls.code.disabled).toBe(true);
    expect(component.editing()).toBe(true);
    component.cancelEdit();
    expect(component.editing()).toBe(false);
  });

  it('Given_SaveFailure_When_Saved_Then_ErrorNotifiedAndFormKept', async () => {
    api.failOn = 'upsert';
    await create();
    component.startAdd();
    component.form.patchValue({ code: 'a', label: 'A' });

    await component.save();

    expect(notifications.added[0].severity).toBe('error');
    expect(component.editing()).toBe(true);
  });

  it('Given_ToggleFailure_When_Toggled_Then_ErrorNotified', async () => {
    api.failOn = 'upsert';
    await create();

    await component.toggleActive({ code: 'a', label: 'A', active: true });

    expect(notifications.added[0].severity).toBe('error');
  });

  // Présentation des écrans (RCT-12-16) : état actif ou inactif en badge, avec un texte.
  it('Given_ActiveAndInactiveEntries_When_Rendered_Then_BadgesAreSuccessAndNeutral', async () => {
    api.items = [
      { code: 'a', label: 'A', active: true },
      { code: 'b', label: 'B', active: false },
    ];

    const el = await create();

    const rows = el.querySelectorAll('[data-testid="referential-row"]');
    expect(rows[0].querySelector('.hy-status-badge')?.getAttribute('data-severity')).toBe('success');
    expect(rows[1].querySelector('.hy-status-badge')?.getAttribute('data-severity')).toBe('neutral');
    expect(rows[1].querySelector('.hy-status-badge')?.textContent?.trim()).not.toBe('');
  });
});
