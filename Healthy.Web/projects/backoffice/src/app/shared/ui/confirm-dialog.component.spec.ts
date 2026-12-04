import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';

import { provideTestTransloco } from '../../testing/transloco-testing';
import { ConfirmDialogComponent } from './confirm-dialog.component';
import type { ConfirmDialogData } from './confirm.service';

/** Référence factice : enregistre les résultats de fermeture. */
class FakeDialogRef {
  readonly results: boolean[] = [];
  close(result: boolean): void {
    this.results.push(result);
  }
}

describe('ConfirmDialogComponent', () => {
  let ref: FakeDialogRef;

  const render = (data: ConfirmDialogData): HTMLElement => {
    ref = new FakeDialogRef();
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: { ui: { confirm: { accept: 'Yes', reject: 'No' } } } }),
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: ref },
      ],
    });
    const fixture = TestBed.createComponent(ConfirmDialogComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  const button = (el: HTMLElement, cls: string): HTMLButtonElement =>
    el.querySelector(`button.${cls}`) as HTMLButtonElement;

  it('Given_HeaderAndMessage_When_Rendered_Then_ShowsThem', () => {
    const el = render({ header: 'Confirm delete', message: 'Delete this patient?' });

    expect(el.querySelector('h2')?.textContent).toContain('Confirm delete');
    expect(el.querySelector('.hd-confirm__message')?.textContent).toContain('Delete this patient?');
  });

  it('Given_Icon_When_Rendered_Then_IconIsHiddenFromAssistiveTechnology', () => {
    const el = render({ header: 'h', message: 'm', icon: 'warning' });

    const icon = el.querySelector('mat-icon');
    expect(icon?.textContent).toContain('warning');
    expect(icon?.getAttribute('aria-hidden')).toBe('true');
  });

  it('Given_NoIcon_When_Rendered_Then_NoIconElement', () => {
    const el = render({ header: 'h', message: 'm' });

    expect(el.querySelector('mat-icon')).toBeNull();
  });

  it('Given_DefaultLabels_When_Rendered_Then_TranslatedYesAndNo', () => {
    const el = render({ header: 'h', message: 'm' });

    expect(button(el, 'hd-confirm__accept').textContent?.trim()).toBe('Yes');
    expect(button(el, 'hd-confirm__reject').textContent?.trim()).toBe('No');
  });

  it('Given_CustomLabels_When_Rendered_Then_UsesThem', () => {
    const el = render({ header: 'h', message: 'm', acceptLabel: 'Delete', rejectLabel: 'Keep' });

    expect(button(el, 'hd-confirm__accept').textContent?.trim()).toBe('Delete');
    expect(button(el, 'hd-confirm__reject').textContent?.trim()).toBe('Keep');
  });

  it('Given_RejectIsFirstButton_When_Rendered_Then_InitialFocusCandidateIsSafeChoice', () => {
    const el = render({ header: 'h', message: 'm' });

    const buttons = Array.from(el.querySelectorAll('button'));
    expect(buttons[0].classList.contains('hd-confirm__reject')).toBe(true);
  });

  it('Given_Danger_When_Rendered_Then_AcceptButtonHasDangerClass', () => {
    const el = render({ header: 'h', message: 'm', danger: true });

    expect(button(el, 'hd-confirm__accept').classList.contains('hd-confirm__accept--danger')).toBe(true);
  });

  it('Given_NoDanger_When_Rendered_Then_NoDangerClass', () => {
    const el = render({ header: 'h', message: 'm' });

    expect(button(el, 'hd-confirm__accept').classList.contains('hd-confirm__accept--danger')).toBe(false);
  });

  it('Given_AcceptClicked_When_Clicked_Then_ClosesWithTrue', () => {
    const el = render({ header: 'h', message: 'm' });

    button(el, 'hd-confirm__accept').click();

    expect(ref.results).toEqual([true]);
  });

  it('Given_RejectClicked_When_Clicked_Then_ClosesWithFalse', () => {
    const el = render({ header: 'h', message: 'm' });

    button(el, 'hd-confirm__reject').click();

    expect(ref.results).toEqual([false]);
  });
});
