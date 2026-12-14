import { Component, ElementRef, inject, Injector } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { focusAfterRender } from './focus';

@Component({ selector: 'hy-focus-host', template: '<button type="button" class="target">Target</button>' })
class HostComponent {
  readonly injector = inject(Injector);
  readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
}

describe('focusAfterRender', () => {
  it('Given_AnElement_When_TheNextRenderCompletes_Then_ItReceivesTheFocus', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const target = fixture.nativeElement.querySelector('.target') as HTMLButtonElement;

    focusAfterRender(fixture.componentInstance.injector, fixture.componentInstance.host, '.target');
    expect(document.activeElement).not.toBe(target);
    fixture.detectChanges();

    expect(document.activeElement).toBe(target);
  });
});
