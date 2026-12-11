import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { Verification } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import { VerificationsService } from '../verifications.service';
import { VerificationListComponent } from './verification-list.component';

class FakeVerifications {
  result: Promise<Verification[]> = Promise.resolve([]);
  calls = 0;
  listPending(): Promise<Verification[]> {
    this.calls++;
    return this.result;
  }
}

class FakeRouter {
  readonly navigated: unknown[][] = [];
  navigate(commands: unknown[]): Promise<boolean> {
    this.navigated.push(commands);
    return Promise.resolve(true);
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
  verifications: {
    title: 'Verifications',
    empty: 'No verification pending',
    kind: { professional: 'Professional', establishment: 'Establishment' },
    columns: { name: 'Name', kind: 'Type', submittedAt: 'Submitted', actions: 'Actions' },
    open: 'Open file',
    errorTitle: 'Verifications',
  },
};

describe('VerificationListComponent', () => {
  let api: FakeVerifications;
  let router: FakeRouter;
  let notifications: FakeNotifications;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: VerificationsService, useValue: api },
        { provide: Router, useValue: router },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(VerificationListComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    api = new FakeVerifications();
    router = new FakeRouter();
    notifications = new FakeNotifications();
  });

  it('Given_EmptyQueues_When_Rendered_Then_ShowsTheEmptyState', async () => {
    const el = await create();

    expect(el.querySelector('[data-testid="queue-empty"]')?.textContent).toContain('No verification pending');
    expect(el.querySelectorAll('[data-testid="queue-row"]').length).toBe(0);
  });

  it('Given_MergedQueue_When_Rendered_Then_OneRowPerSubject', async () => {
    api.result = Promise.resolve([
      { subjectId: 'p1', subjectKind: 'professional', displayName: 'Awa Traoré', submittedAt: '2026-12-01T10:00:00Z' },
      { subjectId: 'e1', subjectKind: 'establishment', displayName: 'Clinique Awa' },
    ]);

    const el = await create();

    const rows = el.querySelectorAll('[data-testid="queue-row"]');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Awa Traoré');
    expect(rows[0].textContent).toContain('Professional');
    expect(rows[1].textContent).toContain('Establishment');
    expect(el.querySelector('[data-testid="queue-empty"]')).toBeNull();
  });

  it('Given_Row_When_OpenClicked_Then_NavigatesToTheFile', async () => {
    api.result = Promise.resolve([{ subjectId: 'e1', subjectKind: 'establishment', displayName: 'Clinique' }]);
    const el = await create();

    (el.querySelector('[data-testid="open-file"]') as HTMLButtonElement).click();

    expect(router.navigated).toEqual([['/verifications', 'establishment', 'e1']]);
  });

  it('Given_ServerError_When_Rendered_Then_NotifiesAndShowsNoRow', async () => {
    api.result = Promise.reject(new Error('boom'));

    const el = await create();

    expect(notifications.added.length).toBe(1);
    expect(notifications.added[0].severity).toBe('error');
    expect(el.querySelectorAll('[data-testid="queue-row"]').length).toBe(0);
  });

  // Présentation des écrans (RCT-12-16) : type et statut en badge.
  it('Given_AQueueRow_When_Rendered_Then_TheKindBadgeIsNeutralAndTheStatusBadgeIsInfo', async () => {
    api.result = Promise.resolve([{ subjectId: 'p1', subjectKind: 'professional', displayName: 'Awa Traoré' }]);

    const el = await create();

    const badges = el.querySelectorAll('[data-testid="queue-row"] .hy-status-badge');
    expect(badges).toHaveLength(2);
    expect(badges[0].getAttribute('data-severity')).toBe('neutral');
    expect(badges[0].textContent).toContain('Professional');
    expect(badges[1].getAttribute('data-severity')).toBe('info');
  });
});
