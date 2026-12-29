import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { SectionCardComponent } from './section-card.component';

@Component({
  imports: [SectionCardComponent],
  template: `<app-ui-section-card title="Section" intro="Intro"
    ><button actions type="button">Modifier</button><p class="body">Corps</p></app-ui-section-card
  >`,
})
class HostComponent {}

describe('SectionCardComponent', () => {
  it('Given_TitleOnly_When_Rendered_Then_H2AndNoIntro', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('h2')?.textContent).toContain('Section');
    expect(el.querySelector('.hy-section-card__intro')).toBeNull();
    expect(el.querySelector('mat-card')?.getAttribute('appearance')).toBe('outlined');
  });

  it('Given_IntroActionsAndBody_When_Rendered_Then_ProjectedInRightPlaces', () => {
    const host = TestBed.createComponent(HostComponent);
    host.detectChanges();
    const el = host.nativeElement as HTMLElement;

    expect(el.querySelector('.hy-section-card__intro')?.textContent).toContain('Intro');
    expect(el.querySelector('.hy-section-card__actions button')?.textContent).toBe('Modifier');
    expect(el.querySelector('mat-card-content .body')?.textContent).toBe('Corps');
  });

  it('Given_Title_When_Rendered_Then_ItIsTheFirstElementOfTheHeader', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.detectChanges();

    // Un élément placé avant lui le décalerait vers le centre (ANO-17-009).
    expect((fixture.nativeElement as HTMLElement).querySelector('.hy-section-card__header')?.firstElementChild?.tagName).toBe('H2');
  });

  it('Given_Title_When_Rendered_Then_CardIsLabelledByTheTitle', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const heading = el.querySelector('h2');

    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading?.id);
    expect(heading?.id).toMatch(/^hy-section-/);
  });

  it('Given_RequiredFlag_When_Rendered_Then_RequiredMarkerAfterTheTitle', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.componentRef.setInput('required', true);
    fixture.detectChanges();
    const marker = (fixture.nativeElement as HTMLElement).querySelector('h2 .hy-required-marker');

    expect(marker?.textContent?.trim()).toBe('*');
    expect(marker?.getAttribute('aria-hidden')).toBe('true');
  });

  it('Given_NoRequiredFlag_When_Rendered_Then_NoMarker', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.hy-required-marker')).toBeNull();
  });

  it('Given_Level3_When_Rendered_Then_TitleIsAnH3LabellingTheSection', () => {
    const fixture = TestBed.createComponent(SectionCardComponent);
    fixture.componentRef.setInput('title', 'Section');
    fixture.componentRef.setInput('level', 3);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const heading = el.querySelector('h3.hy-section-card__title');

    expect(el.querySelector('h2')).toBeNull();
    expect(heading?.textContent).toContain('Section');
    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading?.id);
  });
});
