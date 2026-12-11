import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { inviteMember, listMembers, Membership, revokeMembership } from '@healthy/shared/api';
import { ActiveEstablishmentService } from '@healthy/shared/establishment';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { FakeApi, provideFakeApi } from '../../../testing/fake-api';
import { problem } from '../../../testing/problem';
import { ScreenHarness } from '../../../testing/screen-harness';
import { EN, ERR } from '../../../testing/translations';
import { MembersComponent } from './members.component';
import { FakeNotifications, provideFakeNotifications } from '../../../testing/notifications';

let notifications: FakeNotifications;

const ID = '11111111-1111-4111-8111-111111111111';
const members: Membership[] = [
  { id: 'm1', professionalEmail: 'awa@example.ci', roles: ['establishment_admin'], status: 'active' },
  { id: 'm2', professionalEmail: 'koffi@example.ci', roles: ['practitioner'], status: 'invited', expiresAt: '2026-12-16T10:00:00Z' },
];

describe('MembersComponent (US-010, RG-011, RG-017)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<MembersComponent>;
  let ui: ScreenHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    api = new FakeApi().on(listMembers, () => members);
    notifications = new FakeNotifications();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN }), provideFakeApi(api), provideFakeNotifications(notifications)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(ActiveEstablishmentService).set(ID);
    fixture = TestBed.createComponent(MembersComponent);
    ui = new ScreenHarness(fixture);
    await ui.settle();
  });

  afterEach(() => sessionStorage.clear());

  it('Given_Members_When_Opened_Then_EachIsListedWithRolesAndStatus', () => {
    const rows = ui.el.querySelectorAll('.members__row');

    expect(rows).toHaveLength(2);
    expect(rows[1].textContent).toContain('koffi@example.ci');
    expect(rows[1].textContent).toContain('Invited');
    // Recette it. 12 (RCT-12-13) : rôles traduits, jamais le code brut.
    expect(rows[0].querySelector('.members__roles')?.textContent?.trim()).toBe('Administrator');
    expect(rows[1].querySelector('.members__roles')?.textContent?.trim()).toBe('Practitioner');
    expect(ui.el.textContent).not.toContain('establishment_admin');
    expect(api.paramsOf(listMembers)[0]).toEqual({ 'X-Establishment-Id': ID });
  });

  it('Given_NoValidEmailOrRole_When_Invited_Then_BlockedLocally', async () => {
    await ui.fill('form.members__invite [formControlName="email"]', 'pas-un-email');
    await ui.submit('form.members__invite');

    expect(api.paramsOf(inviteMember)).toHaveLength(0);
    expect(ui.el.querySelectorAll('mat-error').length).toBeGreaterThanOrEqual(1);
  });

  it('Given_AnEmailAndARole_When_Invited_Then_InvitationIsSentAndTheListReloaded', async () => {
    api.on(inviteMember, () => ({ id: 'm3', status: 'invited' }));
    await ui.fill('form.members__invite [formControlName="email"]', 'nouveau@example.ci');
    await ui.check('form.members__invite input[data-role="secretary"]', true);

    await ui.submit('form.members__invite');

    const params = api.paramsOf(inviteMember)[0] as { 'X-Establishment-Id': string; 'Idempotency-Key': string; body: unknown };
    expect(params['X-Establishment-Id']).toBe(ID);
    expect(params['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    expect(params.body).toEqual({ professionalEmail: 'nouveau@example.ci', roles: ['secretary'] });
    expect(api.paramsOf(listMembers)).toHaveLength(2);
    expect(ui.text('.members__invited')).toContain('nouveau@example.ci');
    expect(notifications.summaries('success')).toEqual(['Invitation sent to nouveau@example.ci.']);
  });

  it('Given_TheRoleCanBeUnchecked_When_Toggled_Then_ItIsRemoved', async () => {
    api.on(inviteMember, () => ({ id: 'm3' }));
    await ui.fill('form.members__invite [formControlName="email"]', 'a@b.ci');
    await ui.check('form.members__invite input[data-role="secretary"]', true);
    await ui.check('form.members__invite input[data-role="reception"]', true);
    await ui.check('form.members__invite input[data-role="secretary"]', false);

    await ui.submit('form.members__invite');

    expect(api.paramsOf(inviteMember)[0]).toMatchObject({ body: { roles: ['reception'] } });
  });

  it('Given_APractitionerRoleForAnUnverifiedProfessional_When_Invited_Then_RG011IsTranslated', async () => {
    api.on(inviteMember, () => {
      throw problem(400, 'staff.practitioner_requires_verification');
    });
    await ui.fill('form.members__invite [formControlName="email"]', 'a@b.ci');
    await ui.check('form.members__invite input[data-role="practitioner"]', true);

    await ui.submit('form.members__invite');

    expect(ui.text('.members__error')).toContain(ERR.staff.practitioner_requires_verification);
  });

  it('Given_NoActiveEstablishment_When_Invited_Then_NothingIsSent', async () => {
    TestBed.inject(ActiveEstablishmentService).set(null);
    await ui.settle();
    await ui.fill('form.members__invite [formControlName="email"]', 'a@b.ci');
    await ui.check('form.members__invite input[data-role="secretary"]', true);

    await ui.submit('form.members__invite');

    expect(api.paramsOf(inviteMember)).toHaveLength(0);
  });

  it('Given_TheLastAdmin_When_Revoked_Then_RG017IsTranslated', async () => {
    api.on(revokeMembership, () => {
      throw problem(400, 'staff.last_establishment_admin');
    });

    await ui.click('.members__row:first-child .members__revoke');

    expect(api.paramsOf(revokeMembership)[0]).toEqual({ membershipId: 'm1', 'X-Establishment-Id': ID });
    expect(ui.text('.members__error')).toContain(ERR.staff.last_establishment_admin);
    expect(notifications.summaries('error')[0]).toContain(ERR.staff.last_establishment_admin);
  });

  it('Given_AMember_When_Revoked_Then_TheListIsReloaded', async () => {
    api.on(revokeMembership, () => undefined);

    await ui.click('.members__row:nth-child(2) .members__revoke');

    expect(api.paramsOf(listMembers)).toHaveLength(2);
    expect(notifications.summaries('success')).toEqual(['Member removed.']);
  });

  it('Given_ARevokedMember_When_Listed_Then_NoRevokeButton', async () => {
    api.on(listMembers, () => [{ id: 'm9', professionalEmail: 'x@y.ci', roles: [], status: 'revoked' }]);
    TestBed.inject(ActiveEstablishmentService).set(null);
    await ui.settle();
    expect(ui.el.querySelectorAll('.members__row')).toHaveLength(0);
    TestBed.inject(ActiveEstablishmentService).set(ID);
    await ui.settle();

    expect(ui.el.querySelector('.members__revoke')).toBeNull();
  });
});
