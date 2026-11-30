import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { BreadcrumbComponent, BreadcrumbItem } from './breadcrumb.component';

describe('BreadcrumbComponent', () => {
  let fixture: ComponentFixture<BreadcrumbComponent>;

  const render = (inputs: {
    items?: BreadcrumbItem[];
    homeLink?: string;
    navAriaLabel?: string;
    homeAriaLabel?: string;
  }): HTMLElement => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    fixture = TestBed.createComponent(BreadcrumbComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_NavLabel_When_Rendered_Then_NavIsLabelled', () => {
    const el = render({ navAriaLabel: 'Fil d’Ariane' });

    expect(el.querySelector('nav')?.getAttribute('aria-label')).toBe('Fil d’Ariane');
  });

  it('Given_NoItems_When_Rendered_Then_OnlyHomeLinkWithAccessibleName', () => {
    const el = render({ homeAriaLabel: 'Accueil' });

    const items = el.querySelectorAll('li');
    expect(items.length).toBe(1);
    const home = el.querySelector('a.hd-breadcrumb__home');
    expect(home?.getAttribute('aria-label')).toBe('Accueil');
    expect(home?.getAttribute('href')).toBe('/');
  });

  it('Given_LinkThenCurrent_When_Rendered_Then_LinkAndAriaCurrentOnLastOnly', () => {
    const el = render({
      items: [{ label: 'Patients', routerLink: '/patients' }, { label: 'Jane Doe' }],
    });

    const link = Array.from(el.querySelectorAll('a')).find((a) => a.textContent?.includes('Patients'));
    expect(link?.getAttribute('href')).toBe('/patients');
    const current = el.querySelector('[aria-current="page"]');
    expect(current?.textContent).toContain('Jane Doe');
    expect(el.querySelectorAll('[aria-current]').length).toBe(1);
  });

  it('Given_Items_When_Rendered_Then_OrderedListInOrderWithHiddenSeparators', () => {
    const el = render({ items: [{ label: 'Staff', routerLink: '/staff' }, { label: 'Dr Smith' }] });

    expect(el.querySelector('ol')).not.toBeNull();
    expect(el.querySelectorAll('li').length).toBe(3);
    const separators = el.querySelectorAll('.hd-breadcrumb__separator');
    expect(separators.length).toBe(2);
    separators.forEach((s) => expect(s.getAttribute('aria-hidden')).toBe('true'));
    const text = el.textContent ?? '';
    expect(text.indexOf('Staff')).toBeLessThan(text.indexOf('Dr Smith'));
  });

  it('Given_SingleCurrentItem_When_Rendered_Then_ItIsTheCurrentPage', () => {
    const el = render({ items: [{ label: 'Access denied' }] });

    expect(el.querySelector('[aria-current="page"]')?.textContent).toContain('Access denied');
  });

  it('Given_CustomHomeLink_When_Rendered_Then_HomeHrefFollowsIt', () => {
    const el = render({ homeLink: '/dashboard' });

    expect(el.querySelector('a.hd-breadcrumb__home')?.getAttribute('href')).toBe('/dashboard');
  });
});
