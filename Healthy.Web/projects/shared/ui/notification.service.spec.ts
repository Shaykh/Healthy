import { TestBed } from '@angular/core/testing';
import { MatSnackBar, MatSnackBarConfig } from '@angular/material/snack-bar';
import { Subject } from 'rxjs';

import { NotificationSnackComponent } from './notification-snack.component';
import { DEFAULT_NOTIFICATION_LIFE_MS, NotificationService } from './notification.service';

/** Référence de snack-bar factice : la fermeture est déclenchée par le test. */
class FakeSnackBarRef {
  readonly dismissed = new Subject<void>();
  afterDismissed(): Subject<void> {
    return this.dismissed;
  }
  dismiss(): void {
    this.dismissed.next();
  }
}

/** Faux MatSnackBar : enregistre les ouvertures (D2 : faux objet simple, pas de spy). */
class FakeSnackBar {
  readonly opened: { component: unknown; config: MatSnackBarConfig }[] = [];
  readonly refs: FakeSnackBarRef[] = [];
  openFromComponent(component: unknown, config: MatSnackBarConfig): FakeSnackBarRef {
    const ref = new FakeSnackBarRef();
    this.opened.push({ component, config });
    this.refs.push(ref);
    return ref;
  }
}

describe('NotificationService', () => {
  let service: NotificationService;
  let snackBar: FakeSnackBar;

  beforeEach(() => {
    snackBar = new FakeSnackBar();
    TestBed.configureTestingModule({ providers: [{ provide: MatSnackBar, useValue: snackBar }] });
    service = TestBed.inject(NotificationService);
  });

  it('Given_NoMessageShown_When_Add_Then_OpensImmediatelyWithMessageAsData', () => {
    service.add({ severity: 'success', summary: 'Saved', detail: 'Patient created' });

    expect(snackBar.opened.length).toBe(1);
    expect(snackBar.opened[0].component).toBe(NotificationSnackComponent);
    expect(snackBar.opened[0].config.data).toEqual({
      severity: 'success',
      summary: 'Saved',
      detail: 'Patient created',
    });
  });

  it('Given_NoLife_When_Add_Then_DefaultDurationAndTopRightPosition', () => {
    service.add({ severity: 'success', summary: 'Saved' });

    const config = snackBar.opened[0].config;
    expect(config.duration).toBe(DEFAULT_NOTIFICATION_LIFE_MS);
    expect(config.horizontalPosition).toBe('right');
    expect(config.verticalPosition).toBe('top');
  });

  it('Given_CustomLife_When_Add_Then_UsesIt', () => {
    service.add({ severity: 'error', summary: 'Failed', life: 8000 });

    expect(snackBar.opened[0].config.duration).toBe(8000);
  });

  it('Given_Severity_When_Add_Then_PanelClassAndPoliteness', () => {
    service.add({ severity: 'error', summary: 'Failed', life: 1 });
    snackBar.refs[0].dismissed.next();
    service.add({ severity: 'success', summary: 'Saved' });

    expect(snackBar.opened[0].config.panelClass).toEqual(['hd-snack', 'hd-snack--error']);
    expect(snackBar.opened[0].config.politeness).toBe('assertive');
    expect(snackBar.opened[1].config.panelClass).toEqual(['hd-snack', 'hd-snack--success']);
    expect(snackBar.opened[1].config.politeness).toBe('polite');
  });

  it('Given_MessageShown_When_AddAnother_Then_QueuedUntilFirstDismissed', () => {
    service.add({ severity: 'success', summary: 'first' });
    service.add({ severity: 'success', summary: 'second' });

    expect(snackBar.opened.length).toBe(1);

    snackBar.refs[0].dismissed.next();

    expect(snackBar.opened.length).toBe(2);
    expect((snackBar.opened[1].config.data as { summary: string }).summary).toBe('second');
  });

  it('Given_ThreeQueuedMessages_When_Dismissed_Then_ShownInOrderOneAtATime', () => {
    service.add({ severity: 'success', summary: 'a' });
    service.add({ severity: 'success', summary: 'b' });
    service.add({ severity: 'success', summary: 'c' });

    snackBar.refs[0].dismissed.next();
    expect(snackBar.opened.length).toBe(2);
    snackBar.refs[1].dismissed.next();
    expect(snackBar.opened.length).toBe(3);

    const summaries = snackBar.opened.map((o) => (o.config.data as { summary: string }).summary);
    expect(summaries).toEqual(['a', 'b', 'c']);
  });

  it.each([
    ['error', 'success'],
    ['success', 'error'],
  ] as const)('Given_AShownMessage_When_TheOppositeOutcomeArrives_Then_ItReplacesItAtOnce (%s then %s)', (first, second) => {
    service.add({ severity: first, summary: 'first' });
    service.add({ severity: first, summary: 'waiting' });
    service.add({ severity: second, summary: 'second' });

    expect((snackBar.opened.at(-1)!.config.data as { summary: string }).summary).toBe('second');
    // Les messages devenus caducs ne sont pas réaffichés ensuite.
    snackBar.refs.at(-1)!.dismissed.next();
    expect(snackBar.opened.length).toBe(2);
  });

  it('Given_QueueDrained_When_AddAgain_Then_OpensImmediately', () => {
    service.add({ severity: 'success', summary: 'a' });
    snackBar.refs[0].dismissed.next();

    service.add({ severity: 'success', summary: 'b' });

    expect(snackBar.opened.length).toBe(2);
  });
});
