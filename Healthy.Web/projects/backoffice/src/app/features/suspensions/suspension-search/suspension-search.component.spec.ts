import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { SuspensionInput } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import type { SubjectKind } from '../../verifications/verifications.service';
import { SuspensionsService, type SuspensionTarget } from '../suspensions.service';
import { SuspensionSearchComponent } from './suspension-search.component';

class FakeSuspensions {
  targets: SuspensionTarget[] = [];
  readonly finds: [SubjectKind, string][] = [];
  readonly suspended: [SubjectKind, string, SuspensionInput][] = [];
  readonly lifted: [SubjectKind, string][] = [];
  failOn: 'find' | 'suspend' | 'lift' | null = null;
  /** Erreur précise renvoyée par `find` (à la place d'une `Error` générique). */
  failWith: unknown = null;

  find(kind: SubjectKind, query: string): Promise<SuspensionTarget[]> {
    this.finds.push([kind, query]);
    if (this.failWith) {
      return Promise.reject(this.failWith);
    }
    return this.failOn === 'find' ? Promise.reject(new Error('x')) : Promise.resolve(this.targets);
  }
  suspend(kind: SubjectKind, id: string, body: SuspensionInput): Promise<void> {
    if (this.failOn === 'suspend') {
      return Promise.reject(new Error('x'));
    }
    this.suspended.push([kind, id, body]);
    return Promise.resolve();
  }
  lift(kind: SubjectKind, id: string): Promise<void> {
    if (this.failOn === 'lift') {
      return Promise.reject(new Error('x'));
    }
    this.lifted.push([kind, id]);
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
  suspensions: {
    title: 'Suspensions',
    kind: { professional: 'Professional', establishment: 'Establishment' },
    queryLabel: { professional: 'Name, e-mail or identifier', establishment: 'Name or identifier' },
    queryTooShort: 'Enter at least 2 characters.',
    columns: { name: 'Name', email: 'E-mail', status: 'Status', actions: 'Actions' },
    search: 'Search',
    noResult: 'No result',
    select: 'Select',
    reasonLabel: 'Reason',
    reasonRequired: 'A reason is required',
    untilLabel: 'Until',
    cancelAppointments: 'Cancel and refund upcoming appointments',
    suspend: 'Suspend',
    lift: 'Lift the suspension',
    suspended: 'Suspended',
    lifted: 'Suspension lifted',
    errorTitle: 'Suspensions',
    cancel: 'Cancel',
  },
};

describe('SuspensionSearchComponent', () => {
  let api: FakeSuspensions;
  let notifications: FakeNotifications;
  let component: SuspensionSearchComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<SuspensionSearchComponent>>;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: SuspensionsService, useValue: api },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(SuspensionSearchComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const search = async (query: string): Promise<void> => {
    component.query.setValue(query);
    await component.search();
    await fixture.whenStable();
  };

  const pick = async (el: HTMLElement): Promise<void> => {
    (el.querySelector('[data-testid="select-target"]') as HTMLButtonElement).click();
    await fixture.whenStable();
  };

  beforeEach(() => {
    api = new FakeSuspensions();
    notifications = new FakeNotifications();
  });

  it('Given_BlankQuery_When_Search_Then_NoCall', async () => {
    await create();

    await search('   ');

    expect(api.finds).toEqual([]);
  });

  it('Given_NoMatch_When_Search_Then_ShowsNoResult', async () => {
    const el = await create();

    await search('inconnu');

    expect(el.querySelector('[data-testid="no-result"]')).not.toBeNull();
  });

  it('Given_Kind_When_Search_Then_UsesTheChosenKind', async () => {
    await create();
    component.kind.set('establishment');

    await search('Clinique');

    expect(api.finds).toEqual([['establishment', 'Clinique']]);
  });

  it('Given_SearchFailure_When_Search_Then_ErrorNotified', async () => {
    api.failOn = 'find';
    await create();

    await search('xy');

    expect(notifications.added[0].severity).toBe('error');
  });

  it('Given_ActiveTarget_When_SuspendedWithReason_Then_SendsReasonUntilAndCancellationOption', async () => {
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'verified' }];
    const el = await create();
    await search('Awa');
    await pick(el);

    component.form.setValue({ reason: 'Fraude avérée', until: '2027-01-15', cancelUpcomingAppointments: true });
    await component.submitSuspension();

    expect(api.suspended).toEqual([
      ['professional', 'p1', { reason: 'Fraude avérée', until: '2027-01-15', cancelUpcomingAppointments: true }],
    ]);
    expect(notifications.added[0].severity).toBe('success');
    expect(component.selected()).toBeNull();
  });

  it('Given_NoUntil_When_Suspended_Then_UntilOmittedAndCancellationOffByDefault', async () => {
    api.targets = [{ kind: 'establishment', id: 'e1', name: 'Clinique', status: 'published' }];
    const el = await create();
    await search('Clinique');
    await pick(el);

    component.form.patchValue({ reason: 'Contrôle' });
    await component.submitSuspension();

    expect(api.suspended).toEqual([['establishment', 'e1', { reason: 'Contrôle', cancelUpcomingAppointments: false }]]);
  });

  it('Given_NoReason_When_Suspended_Then_BlockedAndNothingSent', async () => {
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'verified' }];
    const el = await create();
    await search('Awa');
    await pick(el);

    await component.submitSuspension();

    expect(api.suspended).toEqual([]);
    expect(component.form.controls.reason.touched).toBe(true);
  });

  it('Given_SuspendFailure_When_Submitted_Then_ErrorNotifiedAndTargetKept', async () => {
    api.failOn = 'suspend';
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'verified' }];
    const el = await create();
    await search('Awa');
    await pick(el);
    component.form.patchValue({ reason: 'Motif' });

    await component.submitSuspension();

    expect(notifications.added[0].severity).toBe('error');
    expect(component.selected()).not.toBeNull();
  });

  it('Given_SuspendedTarget_When_Selected_Then_OffersLiftingInsteadOfSuspending', async () => {
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'suspended' }];
    const el = await create();
    await search('Awa');
    await pick(el);

    expect(el.querySelector('[data-testid="lift"]')).not.toBeNull();
    expect(el.querySelector('[data-testid="suspension-form"]')).toBeNull();

    await component.lift();

    expect(api.lifted).toEqual([['professional', 'p1']]);
    expect(notifications.added[0].severity).toBe('success');
    expect(component.selected()).toBeNull();
  });

  it('Given_LiftFailure_When_Lifting_Then_ErrorNotified', async () => {
    api.failOn = 'lift';
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'suspended' }];
    const el = await create();
    await search('Awa');
    await pick(el);

    await component.lift();

    expect(notifications.added[0].severity).toBe('error');
  });

  it('Given_NoSelection_When_SubmitOrLift_Then_NoCall', async () => {
    await create();

    await component.submitSuspension();
    await component.lift();

    expect(api.suspended).toEqual([]);
    expect(api.lifted).toEqual([]);
  });

  it('Given_Selection_When_Cancelled_Then_SelectionCleared', async () => {
    api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa', status: 'verified' }];
    const el = await create();
    await search('Awa');
    await pick(el);

    component.clearSelection();

    expect(component.selected()).toBeNull();
  });

  // Recherche de l'administrateur (RCT-12-20, R4).
  describe('admin search (RCT-12-20)', () => {
    const label = (el: HTMLElement): string => Array.from(el.querySelectorAll('mat-label')).map((l) => l.textContent).join('|');

    it('Given_OneCharacter_When_Search_Then_ALocalMessageIsShownAndNothingIsCalled', async () => {
      const el = await create();

      await search(' a ');

      expect(api.finds).toEqual([]);
      expect(el.querySelector('[data-testid="query-too-short"]')?.textContent).toContain('at least 2 characters');
      expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
    });

    it('Given_ATooShortMessage_When_ASearchIsLaunchedWithEnoughCharacters_Then_TheMessageDisappears', async () => {
      const el = await create();
      await search('a');

      await search('awa');

      expect(el.querySelector('[data-testid="query-too-short"]')).toBeNull();
      expect(api.finds).toEqual([['professional', 'awa']]);
    });

    it('Given_AVerifiedProfessionalFoundByName_When_Searched_Then_TheEmailAndTheRealStatusBadgeAreShown', async () => {
      api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa Traoré', email: 'awa@example.org', status: 'verified' }];
      const el = await create();
      TestBed.inject(TranslocoService).setTranslation({ verifications: { status: { verified: 'Verified' } } }, 'en', { merge: true });

      await search('Traoré');

      expect(el.querySelector('table')?.textContent).toContain('awa@example.org');
      const badge = el.querySelector('table .hy-status-badge');
      expect(badge?.textContent).toContain('Verified');
      expect(badge?.getAttribute('data-severity')).toBe('success');
      await pick(el);
      expect(el.querySelector('[data-testid="open-suspension"]')).not.toBeNull();
      expect(el.querySelector('[data-testid="lift"]')).toBeNull();
    });

    it('Given_APublishedEstablishmentFoundByName_When_Searched_Then_NoEmailColumnAndTheSuspendButtonIsOffered', async () => {
      api.targets = [{ kind: 'establishment', id: 'e1', name: 'Clinique Sainte-Marie', status: 'published' }];
      const el = await create();
      component.setKind('establishment');

      await search('Sainte');

      expect(api.finds).toEqual([['establishment', 'Sainte']]);
      expect(el.querySelectorAll('table th').length).toBe(3);
      expect(el.querySelector('table')?.textContent).not.toContain('E-mail');
      await pick(el);
      expect(el.querySelector('[data-testid="open-suspension"]')).not.toBeNull();
    });

    it('Given_ASuspendedProfessionalFoundByName_When_Selected_Then_OnlyTheLiftActionIsOffered', async () => {
      api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa Traoré', email: 'awa@example.org', status: 'suspended' }];
      const el = await create();

      await search('Awa');
      await pick(el);

      expect(el.querySelector('[data-testid="lift"]')).not.toBeNull();
      expect(el.querySelector('[data-testid="open-suspension"]')).toBeNull();
    });

    it('Given_EachKind_When_Displayed_Then_TheHelpLabelListsTheSearchableFields', async () => {
      const el = await create();
      await fixture.whenStable();
      expect(label(el)).toContain('Name, e-mail or identifier');

      component.setKind('establishment');
      await fixture.whenStable();

      expect(label(el)).toContain('Name or identifier');
      expect(label(el)).not.toContain('e-mail');
    });

    it('Given_ARejectedSearch_When_Searched_Then_TheErrorIsTranslatedAndNoResultStateIsNotShown', async () => {
      const el = await create();
      api.failWith = new HttpErrorResponse({ status: 500 });

      await search('awa');

      expect(notifications.added[0].severity).toBe('error');
      expect(notifications.added[0].detail).toBe(TestBed.inject(TranslocoService).translate('httpError.server', { status: 500 }));
      expect(notifications.added[0].detail).not.toContain('httpError.');
      expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
    });
  });

  // Formulaire de suspension affiché à la demande (RCT-12-14).
  describe('on-demand suspension form (RCT-12-14)', () => {
    const verified: SuspensionTarget = { kind: 'professional', id: 'p1', name: 'Awa', status: 'verified' };
    const other: SuspensionTarget = { kind: 'professional', id: 'p2', name: 'Koffi', status: 'verified' };

    const query = (el: HTMLElement, testId: string): HTMLElement | null => el.querySelector(`[data-testid="${testId}"]`);
    const click = async (el: HTMLElement, testId: string): Promise<void> => {
      (query(el, testId) as HTMLButtonElement).click();
      await fixture.whenStable();
    };
    const reason = (el: HTMLElement): HTMLTextAreaElement => el.querySelector('textarea[formControlName="reason"]') as HTMLTextAreaElement;
    const submitForm = async (el: HTMLElement): Promise<void> => {
      (query(el, 'suspension-form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      await fixture.whenStable();
    };

    it('Given_ANonSuspendedAccount_When_Selected_Then_ASuspendButtonIsShownWithoutTheForm', async () => {
      api.targets = [verified];
      const el = await create();
      await search('Awa');

      await pick(el);

      expect(query(el, 'open-suspension')?.textContent).toContain('Suspend');
      expect(query(el, 'suspension-form')).toBeNull();
      expect(el.querySelector('.suspensions__panel h3')?.textContent).toContain('Awa');
    });

    it('Given_TheSuspendButton_When_Clicked_Then_TheFormIsShownTheButtonIsHiddenAndTheReasonFocused', async () => {
      api.targets = [verified];
      const el = await create();
      await search('Awa');
      await pick(el);

      await click(el, 'open-suspension');

      expect(query(el, 'suspension-form')).not.toBeNull();
      expect(query(el, 'open-suspension')).toBeNull();
      expect(document.activeElement).toBe(reason(el));
    });

    it('Given_AnOpenForm_When_Cancelled_Then_ItIsClosedAndClearedAndTheFocusGoesBackToTheButton', async () => {
      api.targets = [verified];
      const el = await create();
      await search('Awa');
      await pick(el);
      await click(el, 'open-suspension');
      component.form.patchValue({ reason: 'Fraude', until: '2027-01-15', cancelUpcomingAppointments: true });

      await click(el, 'cancel-suspension');

      expect(query(el, 'suspension-form')).toBeNull();
      expect(document.activeElement).toBe(query(el, 'open-suspension'));
      expect(component.selected()).toEqual(verified);
      expect(api.suspended).toEqual([]);
      await click(el, 'open-suspension');
      expect(reason(el).value).toBe('');
      expect(component.form.getRawValue()).toEqual({ reason: '', until: '', cancelUpcomingAppointments: false });
    });

    it('Given_AnOpenForm_When_AnotherAccountIsSelected_Then_TheFormIsClosed', async () => {
      api.targets = [verified, other];
      const el = await create();
      await search('aw');
      await pick(el);
      await click(el, 'open-suspension');
      component.form.patchValue({ reason: 'Fraude' });

      component.select(other);
      await fixture.whenStable();

      expect(query(el, 'suspension-form')).toBeNull();
      expect(query(el, 'open-suspension')).not.toBeNull();
      expect(component.form.getRawValue().reason).toBe('');
    });

    it('Given_AnOpenForm_When_Suspended_Then_TheFormIsClosedAndTheNextSelectionStartsWithTheButton', async () => {
      api.targets = [verified];
      const el = await create();
      await search('Awa');
      await pick(el);
      await click(el, 'open-suspension');
      component.form.patchValue({ reason: 'Fraude' });

      await submitForm(el);

      expect(api.suspended).toHaveLength(1);
      expect(query(el, 'suspension-form')).toBeNull();
      await search('Awa');
      await pick(el);
      expect(query(el, 'suspension-form')).toBeNull();
      expect(query(el, 'open-suspension')).not.toBeNull();
    });

    it('Given_AServerError_When_Suspended_Then_TheFormStaysOpenWithTheInput', async () => {
      api.failOn = 'suspend';
      api.targets = [verified];
      const el = await create();
      await search('Awa');
      await pick(el);
      await click(el, 'open-suspension');
      component.form.patchValue({ reason: 'Fraude' });

      await submitForm(el);

      expect(notifications.added[0].severity).toBe('error');
      expect(query(el, 'suspension-form')).not.toBeNull();
      expect(reason(el).value).toBe('Fraude');
    });

    it('Given_NoReason_When_Submitted_Then_TheFormStaysOpen', async () => {
      api.targets = [verified];
      const el = await create();
      await search('Awa');
      await pick(el);
      await click(el, 'open-suspension');

      await submitForm(el);

      expect(api.suspended).toEqual([]);
      expect(query(el, 'suspension-form')).not.toBeNull();
    });

    it('Given_ASuspendedAccount_When_Selected_Then_OnlyTheLiftButtonIsShown', async () => {
      api.targets = [{ ...verified, status: 'suspended' }];
      const el = await create();
      await search('Awa');

      await pick(el);

      expect(query(el, 'lift')).not.toBeNull();
      expect(query(el, 'open-suspension')).toBeNull();
    });
  });

  // Présentation des écrans (RCT-12-16) : statut en badge, libellé traduit ou code brut, sévérité attendue par statut.
  describe('status badges (RCT-12-16)', () => {
    it('Given_ATranslatedSuspendedResult_When_Searched_Then_TheBadgeIsDangerWithItsLabelInTheTableAndThePanel', async () => {
      api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa Traoré', status: 'suspended' }];
      const el = await create();
      TestBed.inject(TranslocoService).setTranslation({ verifications: { status: { suspended: 'Suspended' } } }, 'en', { merge: true });
      await search('Awa');

      const inTable = el.querySelector('table .hy-status-badge');
      expect(inTable?.getAttribute('data-severity')).toBe('danger');
      expect(inTable?.textContent).toContain('Suspended');
      await pick(el);
      expect(el.querySelector('.suspensions__panel .hy-status-badge')?.getAttribute('data-severity')).toBe('danger');
    });

    it('Given_AnUntranslatedStatus_When_Searched_Then_TheBadgeShowsTheRawCodeAsNeutral', async () => {
      api.targets = [{ kind: 'professional', id: 'p1', name: 'Awa Traoré', status: 'something_new' }];
      const el = await create();
      await search('Awa');

      const badge = el.querySelector('table .hy-status-badge');
      expect(badge?.textContent).toContain('something_new');
      expect(badge?.getAttribute('data-severity')).toBe('neutral');
    });
  });
});
