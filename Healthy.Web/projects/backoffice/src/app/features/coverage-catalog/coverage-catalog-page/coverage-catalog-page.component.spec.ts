import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { CoverageCatalogImport, CoverageCatalogVersionSummary } from '@healthy/shared/api';
import { HTTP_ERROR_EN, provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationService, type NotificationMessage } from '@healthy/shared/ui';
import { parseCatalogFile } from '../coverage-catalog-file';
import { CoverageCatalogService } from '../coverage-catalog.service';
import { CoverageCatalogPageComponent } from './coverage-catalog-page.component';

class FakeService {
  versions: CoverageCatalogVersionSummary[] = [];
  readonly imported: CoverageCatalogImport[] = [];
  failOn: 'list' | 'import' | null = null;

  listVersions(): Promise<CoverageCatalogVersionSummary[]> {
    return this.failOn === 'list' ? Promise.reject(new Error('x')) : Promise.resolve(this.versions);
  }
  import(body: CoverageCatalogImport): Promise<void> {
    if (this.failOn === 'import') {
      return Promise.reject(new Error('x'));
    }
    this.imported.push(body);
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
  coverageCatalog: {
    title: 'CMU catalogue',
    intro: 'intro',
    importTitle: 'Import',
    chooseFile: 'Choose a JSON file',
    previewTitle: 'Preview',
    source: 'Source',
    referenceDate: 'Reference date',
    services: 'Services',
    establishments: 'Conventioned establishments',
    confirm: 'Confirm the import',
    cancel: 'Cancel',
    imported: 'Catalogue imported',
    errorTitle: 'CMU catalogue',
    historyTitle: 'History',
    empty: 'No version imported.',
    current: 'In force',
    columns: { source: 'Source', referenceDate: 'Reference date', importedAt: 'Imported on', importedBy: 'Imported by', services: 'Services', establishments: 'Establishments', status: 'Status' },
    errors: { notJson: 'Not JSON', invalidShape: 'Invalid shape' },
    format: {
      title: 'Expected file format',
      intro: 'One JSON object',
      exampleTitle: 'Example',
      fields: {
        source: 'Origin',
        referenceDate: 'Reference date',
        coveredServices: 'Covered services',
        serviceCode: 'Unique code',
        serviceLabel: 'Label',
        servicePatientShareRate: 'Patient share',
        conventionedEstablishmentIds: 'Establishment identifiers',
      },
    },
  },
};

const VALID = {
  source: 'fictif',
  referenceDate: '2026-12-01',
  coveredServices: [{ code: 'A', label: 'Un', patientShareRate: 0.1 }],
  conventionedEstablishmentIds: ['00000000-0000-0000-0000-00000000c001'],
};

const fileOf = (text: string): File => new File([text], 'catalogue.json', { type: 'application/json' });

describe('CoverageCatalogPageComponent', () => {
  let api: FakeService;
  let notifications: FakeNotifications;
  let component: CoverageCatalogPageComponent;
  let fixture: ReturnType<typeof TestBed.createComponent<CoverageCatalogPageComponent>>;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: CoverageCatalogService, useValue: api },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(CoverageCatalogPageComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    api = new FakeService();
    notifications = new FakeNotifications();
  });

  it('Given_NoVersion_When_Rendered_Then_EmptyHistory', async () => {
    const el = await create();

    expect(el.querySelector('[data-testid="history-empty"]')).not.toBeNull();
  });

  it('Given_Versions_When_Rendered_Then_RowsWithCurrentBadgeOnTheFirst', async () => {
    api.versions = [
      { id: '1', source: 'b', referenceDate: '2026-12-01', importedAt: '2026-12-17T10:00:00Z', importedBy: 'kc-1', serviceCount: 2, conventionedEstablishmentCount: 1, current: true },
      { id: '2', source: 'a', referenceDate: '2026-11-01', importedAt: '2026-11-17T10:00:00Z', importedBy: 'kc-1', serviceCount: 1, conventionedEstablishmentCount: 0, current: false },
    ];

    const el = await create();

    expect(el.querySelectorAll('[data-testid="history-row"]').length).toBe(2);
    expect(el.querySelectorAll('[data-testid="current-badge"]').length).toBe(1);
  });

  it('Given_ImportCard_When_Rendered_Then_ExpectedFileFormatIsDescribedWithAValidExample', async () => {
    const el = await create();

    const format = el.querySelector('[data-testid="format"]') as HTMLElement;
    expect(format.textContent).toContain('Expected file format');
    for (const field of ['source', 'referenceDate', 'coveredServices', 'code', 'label', 'patientShareRate', 'conventionedEstablishmentIds']) {
      expect(format.textContent).toContain(field);
    }
    expect(format.textContent).not.toContain('coverageCatalog.format');
    const example = (el.querySelector('[data-testid="format-example"]') as HTMLElement).textContent ?? '';
    expect(parseCatalogFile(example).ok).toBe(true);
  });

  it('Given_HistoryFailure_When_Loaded_Then_ErrorNotified', async () => {
    api.failOn = 'list';

    await create();

    expect(notifications.added[0].severity).toBe('error');
  });

  it('Given_ValidFile_When_Chosen_Then_PreviewShowsCountsAndNothingIsSentYet', async () => {
    const el = await create();

    await component.onFile(fileOf(JSON.stringify(VALID)));
    await fixture.whenStable();

    const preview = el.querySelector('[data-testid="preview"]') as HTMLElement;
    expect(preview.textContent).toContain('fictif');
    expect(preview.textContent).toContain('1');
    expect(api.imported).toEqual([]);
  });

  it('Given_InvalidFile_When_Chosen_Then_ErrorShownAndNoPreview', async () => {
    const el = await create();

    await component.onFile(fileOf('{oops'));
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="preview"]')).toBeNull();
    expect((el.querySelector('[data-testid="file-error"]') as HTMLElement).textContent).toContain('Not JSON');
  });

  it('Given_Preview_When_Confirmed_Then_ImportsReloadsAndClearsPreview', async () => {
    const el = await create();
    await component.onFile(fileOf(JSON.stringify(VALID)));
    await fixture.whenStable();

    (el.querySelector('[data-testid="confirm"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.imported).toEqual([VALID]);
    expect(notifications.added[0].severity).toBe('success');
    expect(el.querySelector('[data-testid="preview"]')).toBeNull();
  });

  it('Given_Preview_When_Cancelled_Then_PreviewClearedAndNothingSent', async () => {
    const el = await create();
    await component.onFile(fileOf(JSON.stringify(VALID)));
    await fixture.whenStable();

    component.cancel();
    await fixture.whenStable();

    expect(el.querySelector('[data-testid="preview"]')).toBeNull();
    expect(api.imported).toEqual([]);
  });

  it('Given_ServerRefusal_When_Confirmed_Then_ErrorNotifiedAndPreviewKept', async () => {
    api.failOn = 'import';
    await create();
    await component.onFile(fileOf(JSON.stringify(VALID)));

    await component.confirm();

    expect(notifications.added[0].severity).toBe('error');
    expect(component.preview()).not.toBeNull();
  });

  it('Given_NoPreview_When_Confirmed_Then_NothingIsSent', async () => {
    await create();

    await component.confirm();

    expect(api.imported).toEqual([]);
  });
});
