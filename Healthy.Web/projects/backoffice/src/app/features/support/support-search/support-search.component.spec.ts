import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { SupportProfessionalAccount } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import { SupportService } from '../support.service';
import { SupportSearchComponent } from './support-search.component';

class FakeSupport {
  accounts: SupportProfessionalAccount[] = [];
  readonly emails: string[] = [];
  fail = false;
  searchProfessionals(email: string): Promise<SupportProfessionalAccount[]> {
    this.emails.push(email);
    return this.fail ? Promise.reject(new Error('x')) : Promise.resolve(this.accounts);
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
  support: {
    title: 'Support',
    emailLabel: 'E-mail',
    emailRequired: 'E-mail required',
    emailInvalid: 'Invalid e-mail',
    search: 'Search',
    noResult: 'No result',
    errorTitle: 'Support',
    memberships: 'Memberships',
    noMembership: 'No membership',
    status: { verified: 'Verified', pending: 'Pending', rejected: 'Rejected', suspended: 'Suspended', draft: 'Draft' },
  },
  membership: {
    roles: { establishment_admin: 'Administrator', practitioner: 'Practitioner' },
    status: { active: 'Active' },
  },
};

const account: SupportProfessionalAccount = {
  id: 'p1',
  firstName: 'Awa',
  lastName: 'Traoré',
  email: 'awa@example.org',
  profession: 'doctor',
  verificationStatus: 'verified',
  memberships: [{ id: 'm1', establishmentId: 'e1', roles: ['establishment_admin', 'practitioner'], status: 'active' }],
};

describe('SupportSearchComponent', () => {
  let api: FakeSupport;
  let notifications: FakeNotifications;
  let component: SupportSearchComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<SupportSearchComponent>>;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: SupportService, useValue: api },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(SupportSearchComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const search = async (email: string): Promise<void> => {
    component.email.setValue(email);
    await component.search();
    await fixture.whenStable();
  };

  beforeEach(() => {
    api = new FakeSupport();
    notifications = new FakeNotifications();
  });

  it('Given_NoSearchYet_When_Rendered_Then_NoResultMessageHidden', async () => {
    const el = await create();

    expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
  });

  it('Given_ExistingAccount_When_Searched_Then_ShowsTheAdministrativeCard', async () => {
    api.accounts = [account];
    const el = await create();

    await search('awa@example.org');

    const card = el.querySelector('[data-testid="account"]') as HTMLElement;
    expect(card.textContent).toContain('Awa Traoré');
    expect(card.textContent).toContain('awa@example.org');
    // Recette it. 12 (RCT-12-13) : rôles et statut traduits (le test attendait auparavant le code brut « establishment_admin »).
    expect(card.querySelector('.support__memberships .support__membership')?.textContent?.replace(/\s+/g, ' ')).toContain('Administrator, Practitioner');
    expect(card.querySelector('.support__memberships .support__membership')?.textContent).toContain('Active');
    expect(card.textContent).not.toContain('establishment_admin');
    expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
  });

  it('Given_UnknownEmail_When_Searched_Then_ShowsNoResult', async () => {
    const el = await create();

    await search('nobody@example.org');

    expect(el.querySelector('[data-testid="no-result"]')).not.toBeNull();
    expect(el.querySelectorAll('[data-testid="account"]').length).toBe(0);
  });

  it('Given_AccountWithoutMembership_When_Searched_Then_ShowsNoMembership', async () => {
    api.accounts = [{ ...account, memberships: [] }];
    const el = await create();

    await search('awa@example.org');

    expect(el.querySelector('[data-testid="no-membership"]')).not.toBeNull();
  });

  it('Given_InvalidEmail_When_Searched_Then_BlockedAndNoCall', async () => {
    await create();

    await search('not-an-email');
    await search('');

    expect(api.emails).toEqual([]);
    expect(component.email.touched).toBe(true);
  });

  it('Given_ServerError_When_Searched_Then_ErrorNotifiedAndNoResultNotShown', async () => {
    api.fail = true;
    const el = await create();

    await search('awa@example.org');

    expect(notifications.added[0].severity).toBe('error');
    expect(el.querySelector('[data-testid="no-result"]')).toBeNull();
  });

  // Présentation des écrans (RCT-12-16) : statuts en badge, champs absents tolérés.
  it.each([
    ['verified', 'success'],
    ['pending', 'info'],
    ['draft', 'neutral'],
    ['rejected', 'danger'],
    ['suspended', 'danger'],
  ] as const)('Given_AnAccountWithStatus%s_When_Searched_Then_TheStatusBadgeSeverityIs%s', async (status, severity) => {
    api.accounts = [{ ...account, verificationStatus: status }];
    const el = await create();

    await search('awa@example.org');

    expect(el.querySelector('.support__status .hy-status-badge')?.getAttribute('data-severity')).toBe(severity);
    expect(el.querySelector('.support__memberships .hy-status-badge')?.getAttribute('data-severity')).toBe('success');
  });

  it('Given_AnAccountWithoutNameStatusProfessionNorMembershipStatus_When_Searched_Then_ItIsShownWithPlaceholders', async () => {
    api.accounts = [
      { id: 'p2', email: 'x@example.org', memberships: [{ id: 'm2', establishmentId: 'e2' }] } as unknown as SupportProfessionalAccount,
    ];
    const el = await create();

    await search('x@example.org');

    const card = el.querySelector('[data-testid="account"]') as HTMLElement;
    expect(card.textContent).toContain('x@example.org');
    expect(card.textContent).toContain('—');
    expect(card.querySelector('.support__status .hy-status-badge')?.getAttribute('data-severity')).toBe('neutral');
    expect(card.querySelector('.support__membership .hy-status-badge')).toBeNull();
    expect(card.querySelector('.support__membership')?.textContent).toContain('e2');
  });
});
