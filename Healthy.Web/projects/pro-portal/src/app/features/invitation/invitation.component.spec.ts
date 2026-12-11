import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { acceptInvitation, getInvitation } from '@healthy/shared/api';
import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { ActiveEstablishmentService, EstablishmentNamesService, TokenRefreshService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR } from '../../testing/translations';
import { InvitationComponent } from './invitation.component';

const ESTABLISHMENT = '11111111-1111-4111-8111-111111111111';
const invitation = {
  id: 'm1',
  establishmentId: ESTABLISHMENT,
  professionalEmail: 'awa@example.ci',
  roles: ['practitioner', 'secretary'],
  status: 'invited' as const,
  expiresAt: '2026-12-16T10:00:00Z',
};

describe('InvitationComponent (US-010, D16)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<InvitationComponent>;
  let ui: ScreenHarness;
  let refreshUntil: ReturnType<typeof vi.fn>;
  let load: ReturnType<typeof vi.fn>;
  const memberships = signal<EstablishmentMembership[]>([]);

  const create = async (token: string | null = 'tok-123'): Promise<void> => {
    sessionStorage.clear();
    api = new FakeApi().on(getInvitation, () => invitation);
    refreshUntil = vi.fn(() => Promise.resolve(true));
    load = vi.fn(() => Promise.resolve());
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => token } } } },
        { provide: TokenRefreshService, useValue: { refreshUntil } },
        { provide: EstablishmentNamesService, useValue: { load } },
        { provide: AuthService, useValue: { establishments: memberships } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(InvitationComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  };

  afterEach(() => sessionStorage.clear());

  it('Given_ALink_When_Opened_Then_TheInvitationIsShownWithRolesAndExpiry', async () => {
    await create();

    expect(api.paramsOf(getInvitation)[0]).toEqual({ token: 'tok-123' });
    expect(ui.text('.invitation__roles')).toContain('Practitioner');
    expect(ui.text('.invitation__email')).toContain('awa@example.ci');
    expect(ui.el.querySelector('.invitation__accept')).not.toBeNull();
  });

  it('Given_AnExpiredInvitation_When_Opened_Then_TheCodeIsTranslatedAndAcceptanceIsNotOffered', async () => {
    await create();
    api.on(getInvitation, () => {
      throw problem(400, 'staff.invitation_expired');
    });
    fixture = TestBed.createComponent(InvitationComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();

    expect(ui.text('.invitation__error')).toContain(ERR.staff.invitation_expired);
    expect(ui.el.querySelector('.invitation__accept')).toBeNull();
  });

  it('Given_ALinkWithoutToken_When_Opened_Then_AnInvalidLinkMessageIsShown', async () => {
    await create(null);

    expect(api.paramsOf(getInvitation)).toHaveLength(0);
    expect(ui.el.querySelector('.invitation__error')).not.toBeNull();
  });

  it('Given_AnInvitation_When_Accepted_Then_TheClaimIsAwaitedThenTheEstablishmentIsActiveInTheSelector', async () => {
    await create();
    api.on(acceptInvitation, () => ({ ...invitation, status: 'active' }));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await ui.click('.invitation__accept');

    const params = api.paramsOf(acceptInvitation)[0] as { token: string; 'Idempotency-Key': string };
    expect(params.token).toBe('tok-123');
    expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    const isReady = refreshUntil.mock.calls[0][0] as (auth: { establishments: () => { id: string }[] }) => boolean;
    expect(isReady({ establishments: () => [{ id: ESTABLISHMENT }] })).toBe(true);
    expect(isReady({ establishments: () => [] })).toBe(false);
    expect(load).toHaveBeenCalled();
    expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBe(ESTABLISHMENT);
    expect(navigate).toHaveBeenCalledWith('/establishment');
  });

  it('Given_TheClaimNeverAppears_When_Accepted_Then_ACreationInProgressMessageIsShown', async () => {
    await create();
    api.on(acceptInvitation, () => ({ ...invitation, status: 'active' }));
    refreshUntil.mockResolvedValue(false);

    await ui.click('.invitation__accept');

    expect(ui.text('.invitation__pending')).toContain('in progress');
  });

  it('Given_AnInvitationForAnotherEmail_When_Accepted_Then_NotFoundIsTranslated', async () => {
    await create();
    api.on(acceptInvitation, () => {
      throw problem(404, 'staff.invitation_not_found');
    });

    await ui.click('.invitation__accept');

    expect(ui.text('.invitation__error')).toContain(ERR.staff.invitation_not_found);
  });
});
