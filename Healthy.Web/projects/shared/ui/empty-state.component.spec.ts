import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { EmptyStateComponent } from './empty-state.component';

@Component({
  imports: [EmptyStateComponent],
  template: `<app-ui-empty-state icon="inbox" message="Rien"><button type="button">Ajouter</button></app-ui-empty-state>`,
})
class HostComponent {}

describe('EmptyStateComponent', () => {
  it('Given_IconAndMessage_When_Rendered_Then_BothShown', () => {
    const fixture = TestBed.createComponent(EmptyStateComponent);
    fixture.componentRef.setInput('icon', 'inbox');
    fixture.componentRef.setInput('message', 'Rien');
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('mat-icon')?.textContent).toContain('inbox');
    expect(el.querySelector('mat-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(el.querySelector('.hy-empty-state__message')?.textContent).toContain('Rien');
  });

  it('Given_ProjectedAction_When_Rendered_Then_ActionShown', () => {
    const host = TestBed.createComponent(HostComponent);
    host.detectChanges();

    expect((host.nativeElement as HTMLElement).querySelector('.hy-empty-state button')?.textContent).toBe('Ajouter');
  });
});
