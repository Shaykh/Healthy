import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { PageHeaderComponent } from './page-header.component';

@Component({
  imports: [PageHeaderComponent],
  template: `<app-ui-page-header title="Titre" intro="Intro" backLink="/home" backLabel="Retour"
    ><button actions type="button">Action</button></app-ui-page-header
  >`,
})
class HostComponent {}

describe('PageHeaderComponent', () => {
  let fixture: ComponentFixture<PageHeaderComponent>;

  const render = (inputs: Record<string, unknown>): HTMLElement => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    fixture = TestBed.createComponent(PageHeaderComponent);
    fixture.componentRef.setInput('title', 'Titre');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_TitleOnly_When_Rendered_Then_H1WithoutIntroNorBackLink', () => {
    const el = render({});

    expect(el.querySelector('h1')?.textContent).toContain('Titre');
    expect(el.querySelector('.hy-page-header__intro')).toBeNull();
    expect(el.querySelector('a')).toBeNull();
  });

  it('Given_IntroAndBackLink_When_Rendered_Then_BothShown', () => {
    const el = render({ intro: 'Intro', backLink: '/x', backLabel: 'Retour' });

    expect(el.querySelector('.hy-page-header__intro')?.textContent).toContain('Intro');
    const link = el.querySelector('a');
    expect(link?.getAttribute('href')).toBe('/x');
    expect(link?.textContent).toContain('Retour');
  });

  it('Given_BackLinkWithoutLabel_When_Rendered_Then_NoLink', () => {
    const el = render({ backLink: '/x' });

    expect(el.querySelector('a')).toBeNull();
  });

  it('Given_ProjectedActions_When_Rendered_Then_ActionsAreInTheHeader', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const host = TestBed.createComponent(HostComponent);
    host.detectChanges();

    expect(host.nativeElement.querySelector('.hy-page-header__actions button')?.textContent).toBe('Action');
  });

  it('Given_Level2_When_Rendered_Then_TitleIsAnH2', () => {
    const el = render({ level: 2 });

    expect(el.querySelector('h1')).toBeNull();
    expect(el.querySelector('h2.hy-page-header__title')?.textContent).toContain('Titre');
  });
});
