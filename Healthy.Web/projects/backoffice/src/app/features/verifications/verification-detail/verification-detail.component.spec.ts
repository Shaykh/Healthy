import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { DocumentLink, EstablishmentVerificationFile, ProfessionalProfile } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import { VerificationsService, type SubjectKind } from '../verifications.service';
import { VerificationDetailComponent } from './verification-detail.component';

class FakeVerifications {
  readonly verified: [SubjectKind, string][] = [];
  readonly rejected: [SubjectKind, string, string][] = [];
  professional: ProfessionalProfile = {
    id: 'p1',
    firstName: 'Awa',
    lastName: 'Traoré',
    profession: 'doctor',
    orderNumber: 'CI-123',
    verificationStatus: 'pending',
    documents: [{ id: 'd1', kind: 'identity' }, { id: 'd2', kind: 'order_card' }],
  };
  establishment: EstablishmentVerificationFile = {
    establishment: { id: 'e1', name: 'Clinique Awa', kind: 'clinic', legalId: 'CI-ABJ', status: 'pending_verification' },
    documents: [{ id: 'd9', kind: 'authorisation' }],
    sites: [{ id: 's1', name: 'Site principal', commune: 'Cocody' } as never],
  };
  failLink = false;
  failOn: 'verify' | 'reject' | 'load' | null = null;

  getProfessionalFile(): Promise<ProfessionalProfile> {
    return this.failOn === 'load' ? Promise.reject(new Error('x')) : Promise.resolve(this.professional);
  }
  getEstablishmentFile(): Promise<EstablishmentVerificationFile> {
    return Promise.resolve(this.establishment);
  }
  documentLink(): Promise<DocumentLink> {
    return this.failLink
      ? Promise.reject(new Error('x'))
      : Promise.resolve({ url: 'https://store/doc?sig=1', expiresAt: '2026-12-09T10:05:00Z' });
  }
  verify(kind: SubjectKind, id: string): Promise<void> {
    if (this.failOn === 'verify') {
      return Promise.reject(new Error('x'));
    }
    this.verified.push([kind, id]);
    return Promise.resolve();
  }
  reject(kind: SubjectKind, id: string, reason: string): Promise<void> {
    if (this.failOn === 'reject') {
      return Promise.reject(new Error('x'));
    }
    this.rejected.push([kind, id, reason]);
    return Promise.resolve();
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
    back: 'Back',
    loadError: 'Could not load the file',
    errorTitle: 'Verifications',
    approve: 'Validate',
    reject: 'Reject',
    approved: 'File validated',
    rejected: 'File rejected',
    documents: 'Documents',
    noDocuments: 'No document',
    openDocument: 'Open',
    reasonLabel: 'Reason',
    reasonRequired: 'A reason is required',
    confirmReject: 'Confirm rejection',
    cancel: 'Cancel',
    fields: { profession: 'Profession', orderNumber: 'Order number', legalId: 'Legal id', kind: 'Kind', status: 'Status', sites: 'Sites' },
    kind: { professional: 'Professional', establishment: 'Establishment' },
    status: { pending: 'Pending', pending_verification: 'Pending', suspended: 'Suspended' },
  },
};

describe('VerificationDetailComponent', () => {
  let api: FakeVerifications;
  let router: FakeRouter;
  let notifications: FakeNotifications;
  let opened: string[];
  let component: VerificationDetailComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<VerificationDetailComponent>>;

  const create = async (kind: string, id: string): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: VerificationsService, useValue: api },
        { provide: Router, useValue: router },
        { provide: NotificationService, useValue: notifications },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ kind, id }) } } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(VerificationDetailComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const click = async (el: HTMLElement, testId: string): Promise<void> => {
    (el.querySelector(`[data-testid="${testId}"]`) as HTMLButtonElement).click();
    await fixture.whenStable();
  };

  beforeEach(() => {
    api = new FakeVerifications();
    router = new FakeRouter();
    notifications = new FakeNotifications();
    opened = [];
    vi.spyOn(window, 'open').mockImplementation((url) => {
      opened.push(String(url));
      return null;
    });
  });

  afterEach(() => vi.restoreAllMocks());

  it('Given_ProfessionalFile_When_Rendered_Then_ShowsIdentityAndDocuments', async () => {
    const el = await create('professional', 'p1');

    expect(el.textContent).toContain('Awa Traoré');
    expect(el.textContent).toContain('CI-123');
    expect(el.querySelectorAll('[data-testid="document"]').length).toBe(2);
  });

  it('Given_EstablishmentFile_When_Rendered_Then_ShowsEstablishmentSitesAndDocuments', async () => {
    const el = await create('establishment', 'e1');

    expect(el.textContent).toContain('Clinique Awa');
    expect(el.querySelectorAll('[data-testid="document"]').length).toBe(1);
    expect(el.querySelectorAll('[data-testid="site"]').length).toBe(1);
  });

  it('Given_FileWithoutDocument_When_Rendered_Then_ShowsNoDocumentMessage', async () => {
    api.professional = { ...api.professional, documents: [] };

    const el = await create('professional', 'p1');

    expect(el.querySelector('[data-testid="no-documents"]')).not.toBeNull();
  });

  it('Given_Document_When_OpenClicked_Then_OpensTheSignedLinkInANewTab', async () => {
    const el = await create('professional', 'p1');

    await click(el, 'open-document');

    expect(opened).toEqual(['https://store/doc?sig=1']);
    expect(window.open).toHaveBeenCalledWith('https://store/doc?sig=1', '_blank', 'noopener');
  });

  it('Given_LinkFailure_When_OpenClicked_Then_ErrorNotifiedAndNothingOpened', async () => {
    api.failLink = true;
    const el = await create('professional', 'p1');

    await click(el, 'open-document');

    expect(opened).toEqual([]);
    expect(notifications.added[0].severity).toBe('error');
  });

  it('Given_File_When_ValidateClicked_Then_VerifiesAndReturnsToTheQueue', async () => {
    const el = await create('professional', 'p1');

    await click(el, 'approve');

    expect(api.verified).toEqual([['professional', 'p1']]);
    expect(notifications.added[0].severity).toBe('success');
    expect(router.navigated).toEqual([['/verifications']]);
  });

  it('Given_ValidationFailure_When_ValidateClicked_Then_ErrorNotifiedAndStaysOnTheFile', async () => {
    api.failOn = 'verify';
    const el = await create('professional', 'p1');

    await click(el, 'approve');

    expect(notifications.added[0].severity).toBe('error');
    expect(router.navigated).toEqual([]);
  });

  it('Given_RejectFormWithoutReason_When_Confirmed_Then_BlockedAndNothingSent', async () => {
    const el = await create('professional', 'p1');
    await click(el, 'reject');

    const confirm = el.querySelector('[data-testid="confirm-reject"]') as HTMLButtonElement;
    expect(confirm.disabled).toBe(true);
    await component.submitReject();

    expect(api.rejected).toEqual([]);
    expect(component.reason.touched).toBe(true);
  });

  it('Given_BlankReason_When_SubmitRejected_Then_Blocked', async () => {
    const el = await create('professional', 'p1');
    await click(el, 'reject');
    component.reason.setValue('   ');

    await component.submitReject();

    expect(api.rejected).toEqual([]);
  });

  it('Given_Reason_When_RejectConfirmed_Then_RejectsWithTheReasonAndReturnsToTheQueue', async () => {
    const el = await create('establishment', 'e1');
    await click(el, 'reject');
    component.reason.setValue('Autorisation illisible');
    await fixture.whenStable();

    await click(el, 'confirm-reject');

    expect(api.rejected).toEqual([['establishment', 'e1', 'Autorisation illisible']]);
    expect(router.navigated).toEqual([['/verifications']]);
  });

  it('Given_RejectFormOpen_When_Cancelled_Then_FormHiddenAndReasonCleared', async () => {
    const el = await create('professional', 'p1');
    await click(el, 'reject');
    component.reason.setValue('x');

    await click(el, 'cancel-reject');

    expect(el.querySelector('[data-testid="reject-form"]')).toBeNull();
    expect(component.reason.value).toBe('');
  });

  it('Given_RejectFailure_When_Confirmed_Then_ErrorNotified', async () => {
    api.failOn = 'reject';
    const el = await create('professional', 'p1');
    await click(el, 'reject');
    component.reason.setValue('Motif');

    await component.submitReject();

    expect(notifications.added[0].severity).toBe('error');
    expect(router.navigated).toEqual([]);
  });

  it('Given_LoadFailure_When_Rendered_Then_ShowsAnErrorAndNoAction', async () => {
    api.failOn = 'load';

    const el = await create('professional', 'p1');

    expect(el.querySelector('[data-testid="load-error"]')).not.toBeNull();
    expect(el.querySelector('[data-testid="approve"]')).toBeNull();
  });

  it('Given_UnknownKind_When_Rendered_Then_ShowsAnError', async () => {
    const el = await create('patient', 'x');

    expect(el.querySelector('[data-testid="load-error"]')).not.toBeNull();
  });

  // Présentation des écrans (RCT-12-16) : type et statut du dossier en badge, sévérité attendue par statut.
  it.each([
    ['pending', 'info'],
    ['suspended', 'danger'],
  ])('Given_AProfessionalFileWithStatus%s_When_Rendered_Then_TheStatusBadgeSeverityIs%s', async (status, severity) => {
    api.professional = { ...api.professional, verificationStatus: status as 'pending' | 'suspended' };

    const el = await create('professional', 'p1');

    const badges = el.querySelectorAll('.verification-detail__badges .hy-status-badge');
    expect(badges[0].getAttribute('data-severity')).toBe('neutral');
    expect(badges[1].getAttribute('data-severity')).toBe(severity);
  });
});
