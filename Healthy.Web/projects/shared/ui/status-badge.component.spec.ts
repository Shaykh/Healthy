import { TestBed } from '@angular/core/testing';

import { Severity, StatusBadgeComponent } from './status-badge.component';

describe('StatusBadgeComponent', () => {
  it.each<Severity>(['success', 'info', 'warning', 'danger', 'neutral'])(
    'Given_Severity_When_Rendered_Then_LabelAndDataSeverity (%s)',
    (severity) => {
      const fixture = TestBed.createComponent(StatusBadgeComponent);
      fixture.componentRef.setInput('label', 'Vérifié');
      fixture.componentRef.setInput('severity', severity);
      fixture.detectChanges();
      const badge = (fixture.nativeElement as HTMLElement).querySelector('.hy-status-badge');

      expect(badge?.textContent?.trim()).toBe('Vérifié');
      expect(badge?.getAttribute('data-severity')).toBe(severity);
    },
  );

  it('Given_NoSeverity_When_Rendered_Then_Neutral', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentRef.setInput('label', 'x');
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.hy-status-badge')?.getAttribute('data-severity')).toBe(
      'neutral',
    );
  });
});
