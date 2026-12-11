import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { NoticeComponent } from './notice.component';

@Component({
  imports: [NoticeComponent],
  template: `<app-ui-notice severity="info" role="note">Contenu</app-ui-notice>`,
})
class HostComponent {}

describe('NoticeComponent', () => {
  const render = (severity: string, role?: string) => {
    const fixture = TestBed.createComponent(NoticeComponent);
    fixture.componentRef.setInput('severity', severity);
    if (role) {
      fixture.componentRef.setInput('role', role);
    }
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector('.hy-notice');
  };

  it('Given_Danger_When_Rendered_Then_RoleAlertByDefault', () => {
    const notice = render('danger');

    expect(notice?.getAttribute('role')).toBe('alert');
    expect(notice?.getAttribute('data-severity')).toBe('danger');
  });

  it.each(['success', 'info', 'warning'])('Given_NonDanger_When_Rendered_Then_RoleStatusByDefault (%s)', (severity) => {
    expect(render(severity)?.getAttribute('role')).toBe('status');
  });

  it('Given_ExplicitRole_When_Rendered_Then_RoleOverridesDefault', () => {
    expect(render('danger', 'status')?.getAttribute('role')).toBe('status');
  });

  it('Given_ProjectedContent_When_Rendered_Then_ContentShown', () => {
    const host = TestBed.createComponent(HostComponent);
    host.detectChanges();
    const notice = (host.nativeElement as HTMLElement).querySelector('.hy-notice');

    expect(notice?.textContent).toContain('Contenu');
    expect(notice?.getAttribute('role')).toBe('note');
  });
});
