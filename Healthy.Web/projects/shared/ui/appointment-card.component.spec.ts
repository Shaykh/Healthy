import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { Appointment } from '@healthy/shared/api';

import en from '../i18n/assets/en.json';
import fr from '../i18n/assets/fr.json';
import { provideTestTransloco } from '../i18n/transloco-testing';
import { AppointmentCardComponent } from './appointment-card.component';

const APPOINTMENT: Appointment = {
  id: 'a1',
  establishmentId: 'e1',
  patientId: 'pt1',
  professionalId: 'p1',
  siteId: 's1',
  code: 'RV-7K2',
  status: 'confirmed',
  start: '2026-12-30T09:30:00Z',
  end: '2026-12-30T10:00:00Z',
  actLabel: 'Consultation',
  professionalDisplayName: 'Dr Awa',
  siteName: 'Cabinet Plateau',
};

@Component({
  imports: [AppointmentCardComponent],
  template: `<app-ui-appointment-card [appointment]="appointment" personName="Aya"><a class="action">Détail</a></app-ui-appointment-card>`,
})
class HostComponent {
  readonly appointment = APPOINTMENT;
}

describe('AppointmentCardComponent (US-034, US-041)', () => {
  const render = async (inputs: Record<string, unknown>, lang: 'fr' | 'en' = 'en') => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ fr, en }, lang)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load(lang));
    const fixture = TestBed.createComponent(AppointmentCardComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_AConfirmedAppointment_When_Rendered_Then_StatusHasColorIconAndWord', async () => {
    const el = await render({ appointment: APPOINTMENT });

    const status = el.querySelector('.appointment-card__status') as HTMLElement;
    expect(status.getAttribute('data-severity')).toBe('success');
    expect(status.querySelector('mat-icon')?.textContent).toContain('check_circle');
    expect(status.querySelector('mat-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(status.textContent).toContain(en.ui.appointmentStatus.confirmed);
  });

  it('Given_AnAppointment_When_Rendered_Then_DateInAbidjanTimeActPractitionerSiteAndCodeAreShown', async () => {
    const el = await render({ appointment: APPOINTMENT }, 'fr');

    const when = el.querySelector('.appointment-card__when')?.textContent ?? '';
    expect(when).toContain('mercredi 30 décembre 2026');
    expect(when).toContain('09:30');
    expect(when).toContain('10:00');
    expect(el.textContent).toContain('Consultation');
    expect(el.textContent).toContain('Dr Awa');
    expect(el.textContent).toContain('Cabinet Plateau');
    expect(el.textContent).toContain('RV-7K2');
  });

  it('Given_ProvidedNames_When_Rendered_Then_TheyReplaceTheAppointmentOnesAndThePersonIsShown', async () => {
    const el = await render({ appointment: APPOINTMENT, practitionerName: 'Dr Koffi', siteName: 'Clinique', personName: 'Patient' });

    expect(el.textContent).toContain('Dr Koffi');
    expect(el.textContent).not.toContain('Dr Awa');
    expect(el.textContent).toContain('Clinique');
    expect(el.querySelector('.appointment-card__person')?.textContent).toContain('Patient');
  });

  it('Given_ProfileLinks_When_Rendered_Then_ThePractitionerAndTheSiteAreLinks', async () => {
    const el = await render({ appointment: APPOINTMENT, practitionerLink: ['/professionals', 'p1'], siteLink: ['/establishments', 'e1'] });

    const practitioner = el.querySelector('.appointment-card__practitioner a');
    expect(practitioner?.textContent?.trim()).toBe('Dr Awa');
    expect(practitioner?.getAttribute('href')).toBe('/professionals/p1');
    const site = el.querySelector('.appointment-card__site a');
    expect(site?.textContent?.trim()).toBe('Cabinet Plateau');
    expect(site?.getAttribute('href')).toBe('/establishments/e1');
  });

  it('Given_NoProfileLink_When_Rendered_Then_TheNamesStayPlainText', async () => {
    const el = await render({ appointment: APPOINTMENT });

    expect(el.querySelector('a')).toBeNull();
  });

  it('Given_AnAppointmentWithoutDetails_When_Rendered_Then_NoEmptyLineIsShown', async () => {
    const el = await render({ appointment: { id: 'a2', status: 'cancelled' } as Appointment });

    for (const part of ['when', 'practitioner', 'site', 'act', 'code', 'person']) {
      expect(el.querySelector(`.appointment-card__${part}`)).toBeNull();
    }
    expect(el.textContent).toContain(en.ui.appointmentStatus.cancelled);
  });

  it('Given_ProjectedActions_When_Rendered_Then_TheyAreInTheCard', async () => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en })] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.appointment-card__actions a.action')).not.toBeNull();
  });
});
