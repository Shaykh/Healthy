import { TestBed } from '@angular/core/testing';

import { InfoListComponent } from './info-list.component';

describe('InfoListComponent', () => {
  const render = (items: { label: string; value: string | null | undefined }[], emptyLabel = 'Non renseigné') => {
    const fixture = TestBed.createComponent(InfoListComponent);
    fixture.componentRef.setInput('items', items);
    fixture.componentRef.setInput('emptyLabel', emptyLabel);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_Items_When_Rendered_Then_DlWithTermAndDefinitionPerItem', () => {
    const el = render([
      { label: 'Nom', value: 'Dupont' },
      { label: 'Ville', value: 'Paris' },
    ]);

    expect(el.querySelector('dl')).not.toBeNull();
    expect(Array.from(el.querySelectorAll('dt')).map((e) => e.textContent?.trim())).toEqual(['Nom', 'Ville']);
    expect(Array.from(el.querySelectorAll('dd')).map((e) => e.textContent?.trim())).toEqual(['Dupont', 'Paris']);
  });

  it.each([null, undefined, '', '   '])('Given_AbsentValue_When_Rendered_Then_EmptyLabelInMutedStyle (%s)', (value) => {
    const el = render([{ label: 'Nom', value }]);

    const dd = el.querySelector('dd');
    expect(dd?.textContent?.trim()).toBe('Non renseigné');
    expect(dd?.classList).toContain('hy-info-list__value--empty');
  });

  it('Given_PresentValue_When_Rendered_Then_NotMuted', () => {
    const el = render([{ label: 'Nom', value: 'Dupont' }]);

    expect(el.querySelector('dd')?.classList).not.toContain('hy-info-list__value--empty');
  });
});
