import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { requestAccountDeletion } from '@healthy/shared/api';
import { AuthService } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmOptions, ConfirmService } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { FakeNotifications, provideFakeNotifications } from '../../testing/notifications';
import { problem } from '../../testing/problem';
import { ScreenHarness } from '../../testing/screen-harness';
import { EN, ERR, T } from '../../testing/translations';
import { AccountDeletionComponent } from './account-deletion.component';

describe('AccountDeletionComponent (US-006 c1, RG-007, D10, D11)', () => {
  let api: FakeApi;
  let fixture: ComponentFixture<AccountDeletionComponent>;
  let screen: ScreenHarness;
  let notifications: FakeNotifications;
  let confirmed: ConfirmOptions[];
  let accept: boolean;
  let logout: ReturnType<typeof vi.fn>;

  const create = async (): Promise<void> => {
    api = new FakeApi().on(requestAccountDeletion, () => ({ requestedAt: '2026-12-14T10:00:00Z', effectiveAt: '2027-01-13T10:00:00Z' }));
    notifications = new FakeNotifications();
    confirmed = [];
    accept = true;
    logout = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        provideFakeApi(api),
        provideFakeNotifications(notifications),
        { provide: AuthService, useValue: { logout } },
        { provide: ConfirmService, useValue: { confirm: (o: ConfirmOptions) => (confirmed.push(o), accept && o.accept()) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(AccountDeletionComponent);
    screen = new ScreenHarness(fixture);
    await screen.settle();
  };

  it('Given_TheScreen_When_Rendered_Then_TheEffectsAreExplainedAndNothingIsRequested', async () => {
    await create();

    expect(screen.el.querySelectorAll('.deletion__effects li').length).toBe(4);
    expect(screen.text('.deletion__effects')).toContain('30 days');
    expect(api.paramsOf(requestAccountDeletion)).toEqual([]);
  });

  it('Given_TheDeleteButton_When_ConfirmedExplicitly_Then_TheRequestIsSentAndTheEffectiveDateIsShownWithAnInvitationToLeave', async () => {
    await create();

    await screen.click('.deletion__ask');

    expect(confirmed[0].danger).toBe(true);
    expect(confirmed[0].acceptLabel).toBe(T.deletion.confirmAccept);
    expect(api.paramsOf(requestAccountDeletion).length).toBe(1);
    expect(screen.text('.deletion__requested')).toContain('2027-01-13');
    expect(screen.el.querySelector('.deletion__ask')).toBeNull();

    await screen.click('.deletion__logout');
    expect(logout).toHaveBeenCalledOnce();
  });

  it('Given_TheConfirmationIsDeclined_When_Deleting_Then_NothingIsSent', async () => {
    await create();
    accept = false;

    await screen.click('.deletion__ask');

    expect(api.paramsOf(requestAccountDeletion)).toEqual([]);
    expect(screen.el.querySelector('.deletion__requested')).toBeNull();
  });

  it('Given_TheOnlyLegalRepresentativeOfADependent_When_Deleting_Then_TheMotivatedRefusalIsShownAndNoDateIsShown', async () => {
    await create();
    api.on(requestAccountDeletion, () => {
      throw problem(409, 'patient.deletion_blocked_by_dependent');
    });

    await screen.click('.deletion__ask');

    expect(screen.text('.deletion__error')).toContain(ERR.patient.deletion_blocked_by_dependent);
    expect(notifications.summaries('error')).toEqual([ERR.patient.deletion_blocked_by_dependent]);
    expect(screen.el.querySelector('.deletion__requested')).toBeNull();
    expect(screen.el.querySelector('.deletion__ask')).not.toBeNull();
  });

  it('Given_ADeletionAlreadyRequested_When_Deleting_Then_TheTranslatedRefusalIsShown', async () => {
    await create();
    api.on(requestAccountDeletion, () => {
      throw problem(409, 'patient.deletion_already_requested');
    });

    await screen.click('.deletion__ask');

    expect(screen.text('.deletion__error')).toContain(ERR.patient.deletion_already_requested);
  });
});
