import { TestBed } from '@angular/core/testing';
import { MAT_SNACK_BAR_DATA, MatSnackBarRef } from '@angular/material/snack-bar';

import { provideTestTransloco } from '../../testing/transloco-testing';
import { NotificationSnackComponent } from './notification-snack.component';
import type { NotificationMessage } from './notification.service';

/** Référence factice : compte les fermetures demandées par le bouton. */
class FakeSnackBarRef {
  dismissWithActionCalls = 0;
  dismissWithAction(): void {
    this.dismissWithActionCalls++;
  }
}

describe('NotificationSnackComponent', () => {
  let ref: FakeSnackBarRef;

  const render = (data: NotificationMessage): HTMLElement => {
    ref = new FakeSnackBarRef();
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: { ui: { notifications: { close: 'Close notification' } } } }),
        { provide: MAT_SNACK_BAR_DATA, useValue: data },
        { provide: MatSnackBarRef, useValue: ref },
      ],
    });
    const fixture = TestBed.createComponent(NotificationSnackComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_SummaryAndDetail_When_Rendered_Then_ShowsBoth', () => {
    const el = render({ severity: 'error', summary: 'Create failed', detail: 'Email is invalid.' });

    expect(el.querySelector('.hd-snack__summary')?.textContent).toContain('Create failed');
    expect(el.querySelector('.hd-snack__detail')?.textContent).toContain('Email is invalid.');
  });

  it('Given_NoDetail_When_Rendered_Then_NoDetailElement', () => {
    const el = render({ severity: 'success', summary: 'Patient created' });

    expect(el.querySelector('.hd-snack__detail')).toBeNull();
  });

  it('Given_Rendered_When_Inspecting_CloseButton_Then_HasTranslatedAriaLabel', () => {
    const el = render({ severity: 'success', summary: 'Saved' });

    const button = el.querySelector('button.hd-snack__close');
    expect(button?.getAttribute('aria-label')).toBe('Close notification');
    expect(button?.getAttribute('type')).toBe('button');
  });

  it('Given_CloseButton_When_Clicked_Then_DismissesWithAction', () => {
    const el = render({ severity: 'success', summary: 'Saved' });

    (el.querySelector('button.hd-snack__close') as HTMLButtonElement).click();

    expect(ref.dismissWithActionCalls).toBe(1);
  });
});
