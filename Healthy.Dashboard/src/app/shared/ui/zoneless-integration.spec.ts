import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatPaginatorIntl, MatPaginatorModule } from '@angular/material/paginator';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '../../testing/transloco-testing';
import { ConfirmService } from './confirm.service';
import { NotificationService } from './notification.service';
import { PAGINATOR_INTL_PROVIDER } from './transloco-paginator-intl';

/**
 * Tests d'intégration avec les vrais composants Angular Material (aucun faux), sans Zone ni détection manuelle :
 * ils détectent un écran qui ne se rafraîchirait pas en mode zoneless (D6) avec la détection OnPush.
 */

const EN = {
  ui: {
    confirm: { accept: 'Yes', reject: 'No' },
    notifications: { close: 'Close notification' },
    paginator: {
      itemsPerPage: 'Rows per page',
      nextPage: 'Next page',
      previousPage: 'Previous page',
      firstPage: 'First page',
      lastPage: 'Last page',
      range: 'Showing {{start}} to {{end}} of {{length}}',
      rangeEmpty: 'No results',
    },
  },
};
const FR = {
  ui: {
    confirm: { accept: 'Oui', reject: 'Non' },
    notifications: { close: 'Fermer la notification' },
    paginator: {
      itemsPerPage: 'Lignes par page',
      nextPage: 'Page suivante',
      previousPage: 'Page précédente',
      firstPage: 'Première page',
      lastPage: 'Dernière page',
      range: 'Affichage de {{start}} à {{end}} sur {{length}}',
      rangeEmpty: 'Aucun résultat',
    },
  },
};

@Component({
  selector: 'app-paginator-host',
  imports: [MatPaginatorModule],
  providers: [PAGINATOR_INTL_PROVIDER],
  template: '<mat-paginator [length]="45" [pageSize]="20" [pageSizeOptions]="[10, 20, 50]" />',
})
class PaginatorHostComponent {}

/** Attend qu'une condition du DOM soit vraie (sans détection de changements manuelle). */
const waitFor = async (condition: () => boolean, timeoutMs = 3000): Promise<void> => {
  const start = Date.now();
  while (!condition()) {
    if (Date.now() - start > timeoutMs) {
      throw new Error('Condition not met within ' + timeoutMs + ' ms');
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }
};

const texts = (selector: string): string[] =>
  Array.from(document.querySelectorAll(selector)).map((e) => e.textContent?.trim() ?? '');

describe('Shared UI with real Angular Material (zoneless)', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN, fr: FR })] });
  });

  afterEach(() => {
    TestBed.inject(MatDialog).closeAll();
  });

  it('Given_Paginator_When_LanguageSwitchesToFrench_Then_RangeAndItemsPerPageRefreshWithoutManualChangeDetection', async () => {
    const transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    const fixture = TestBed.createComponent(PaginatorHostComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    await waitFor(() => (el.querySelector('.mat-mdc-paginator-range-label')?.textContent ?? '').includes('Showing 1 to 20 of 45'));
    expect(el.querySelector('.mat-mdc-paginator-page-size-label')?.textContent).toContain('Rows per page');

    transloco.setActiveLang('fr');
    await waitFor(() => (el.querySelector('.mat-mdc-paginator-range-label')?.textContent ?? '').includes('Affichage de 1 à 20 sur 45'));

    expect(el.querySelector('.mat-mdc-paginator-page-size-label')?.textContent).toContain('Lignes par page');
  });

  it('Given_DestroyedPaginatorHost_When_LanguageSwitches_Then_IntlNoLongerUpdatesNorEmits', async () => {
    const transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    const fixture = TestBed.createComponent(PaginatorHostComponent);
    await fixture.whenStable();
    const intl = fixture.debugElement.injector.get(MatPaginatorIntl);
    let changes = 0;
    intl.changes.subscribe(() => changes++);
    expect(intl.itemsPerPageLabel).toBe('Rows per page');

    fixture.destroy();
    transloco.setActiveLang('fr');
    await firstValueFrom(transloco.load('fr'));
    await new Promise((resolve) => setTimeout(resolve, 20));

    expect(intl.itemsPerPageLabel).toBe('Rows per page');
    expect(changes).toBe(0);
  });

  it('Given_TwoNotifications_When_FirstExpires_Then_SecondAppearsOnlyAfterwards', async () => {
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const notifications = TestBed.inject(NotificationService);

    notifications.add({ severity: 'success', summary: 'First', life: 60 });
    notifications.add({ severity: 'error', summary: 'Second', detail: 'Boom', life: 60 });

    await waitFor(() => texts('.hd-snack__summary').includes('First'));
    expect(texts('.hd-snack__summary')).not.toContain('Second');
    await waitFor(() => texts('.hd-snack__summary').includes('Second'), 5000);
    expect(texts('.hd-snack__detail')).toContain('Boom');
    expect(document.querySelector('.hd-snack--error')).not.toBeNull();
  });

  it('Given_Notification_When_CloseButtonClicked_Then_NextOneIsShown', async () => {
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const notifications = TestBed.inject(NotificationService);
    notifications.add({ severity: 'success', summary: 'One', life: 60000 });
    notifications.add({ severity: 'success', summary: 'Two', life: 60000 });
    await waitFor(() => texts('.hd-snack__summary').includes('One'));

    (document.querySelector('button.hd-snack__close') as HTMLButtonElement).click();

    await waitFor(() => texts('.hd-snack__summary').includes('Two'), 5000);
  });

  it('Given_Confirmation_When_YesClicked_Then_AcceptRunsAndDialogCloses', async () => {
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const confirm = TestBed.inject(ConfirmService);
    let accepted = 0;
    let rejected = 0;

    confirm.confirm({
      header: 'Confirm delete',
      message: 'Delete this patient?',
      icon: 'warning',
      danger: true,
      accept: () => accepted++,
      reject: () => rejected++,
    });
    await waitFor(() => document.querySelector('mat-dialog-container .hd-confirm__accept') !== null);

    await waitFor(() => document.querySelector('[role="alertdialog"]') !== null);
    expect(texts('mat-dialog-container .hd-confirm__accept')).toEqual(['Yes']);
    (document.querySelector('mat-dialog-container .hd-confirm__accept') as HTMLButtonElement).click();

    await waitFor(() => accepted === 1);
    await waitFor(() => TestBed.inject(MatDialog).openDialogs.length === 0, 5000);
    expect(rejected).toBe(0);
  });

  it('Given_Confirmation_When_Opened_Then_AlertDialogIsDescribedByItsMessage', async () => {
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));

    TestBed.inject(ConfirmService).confirm({
      header: 'Confirm delete',
      message: 'Delete this patient?',
      accept: () => undefined,
    });
    await waitFor(() => document.querySelector('[role="alertdialog"]') !== null);

    const dialog = document.querySelector('[role="alertdialog"]') as HTMLElement;
    const describedBy = dialog.getAttribute('aria-describedby');
    expect(describedBy).toBeTruthy();
    expect(document.getElementById(describedBy as string)?.textContent?.trim()).toBe('Delete this patient?');
  });

  it('Given_Confirmation_When_NoClicked_Then_RejectRunsAndAcceptDoesNot', async () => {
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const confirm = TestBed.inject(ConfirmService);
    let accepted = 0;
    let rejected = 0;

    confirm.confirm({ header: 'h', message: 'm', accept: () => accepted++, reject: () => rejected++ });
    await waitFor(() => document.querySelector('mat-dialog-container .hd-confirm__reject') !== null);
    (document.querySelector('mat-dialog-container .hd-confirm__reject') as HTMLButtonElement).click();

    await waitFor(() => rejected === 1);
    expect(accepted).toBe(0);
  });
});
