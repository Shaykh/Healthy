import { TestBed } from '@angular/core/testing';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { Observable, of } from 'rxjs';

import { ConfirmDialogComponent } from './confirm-dialog.component';
import { ConfirmService } from './confirm.service';

/** Faux MatDialog : enregistre l'ouverture et renvoie le résultat choisi par le test (D2 : faux objet simple). */
class FakeDialog {
  result: boolean | undefined = true;
  component: unknown;
  config: MatDialogConfig | undefined;
  open(component: unknown, config: MatDialogConfig): { afterClosed: () => Observable<boolean | undefined> } {
    this.component = component;
    this.config = config;
    return { afterClosed: () => of(this.result) };
  }
}

describe('ConfirmService', () => {
  let service: ConfirmService;
  let dialog: FakeDialog;
  let accepted: number;
  let rejected: number;

  const options = (withReject: boolean) => ({
    message: 'Delete this patient?',
    header: 'Confirm delete',
    icon: 'warning',
    danger: true,
    accept: () => accepted++,
    ...(withReject ? { reject: () => rejected++ } : {}),
  });

  beforeEach(() => {
    dialog = new FakeDialog();
    accepted = 0;
    rejected = 0;
    TestBed.configureTestingModule({ providers: [{ provide: MatDialog, useValue: dialog }] });
    service = TestBed.inject(ConfirmService);
  });

  it('Given_Options_When_Confirm_Then_OpensAlertDialogWithDataWithoutCallbacks', () => {
    service.confirm(options(true));

    expect(dialog.component).toBe(ConfirmDialogComponent);
    expect(dialog.config?.role).toBe('alertdialog');
    expect(dialog.config?.data).toEqual({
      message: 'Delete this patient?',
      header: 'Confirm delete',
      icon: 'warning',
      danger: true,
    });
    expect(dialog.config?.restoreFocus).toBe(true);
  });

  it('Given_UserAccepts_When_Confirm_Then_AcceptCalledOnly', () => {
    dialog.result = true;

    service.confirm(options(true));

    expect(accepted).toBe(1);
    expect(rejected).toBe(0);
  });

  it('Given_UserRejects_When_Confirm_Then_RejectCalledOnly', () => {
    dialog.result = false;

    service.confirm(options(true));

    expect(accepted).toBe(0);
    expect(rejected).toBe(1);
  });

  it('Given_DialogDismissedWithoutChoice_When_Confirm_Then_TreatedAsReject', () => {
    dialog.result = undefined;

    service.confirm(options(true));

    expect(accepted).toBe(0);
    expect(rejected).toBe(1);
  });

  it('Given_NoRejectCallback_When_UserRejects_Then_NothingHappens', () => {
    dialog.result = false;

    service.confirm(options(false));

    expect(accepted).toBe(0);
    expect(rejected).toBe(0);
  });
});
