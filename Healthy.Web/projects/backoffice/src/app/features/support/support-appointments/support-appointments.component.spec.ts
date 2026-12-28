import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import type { PagedSupportAppointments, SupportAppointment } from '@healthy/shared/api';
import { mergeTranslations, provideTestTransloco } from '@healthy/shared/i18n';

import enApp from '../../../../../public/i18n/en.json';
import enShared from '../../../../../../shared/i18n/assets/en.json';
import { SupportService } from '../support.service';
import { SupportAppointmentsComponent } from './support-appointments.component';

const appointment: SupportAppointment = {
  code: 'RV-7K2',
  start: '2026-03-10T09:30:00Z',
  professionalDisplayName: 'Dr Awa',
  siteName: 'Cabinet Plateau',
  status: 'pending_payment',
};

class FakeSupport {
  readonly calls: { id: string; page: number }[] = [];
  items = [appointment];
  total = 1;
  failure: unknown = null;
  getPatientAppointments(id: string, page: number): Promise<PagedSupportAppointments> {
    this.calls.push({ id, page });
    return this.failure ? Promise.reject(this.failure) : Promise.resolve({ items: this.items, page, pageSize: 20, totalCount: this.total });
  }
}

describe('SupportAppointmentsComponent (US-016, RG-019, D16)', () => {
  let api: FakeSupport;
  let el: HTMLElement;
  let settle: () => Promise<void>;

  beforeEach(() => {
    api = new FakeSupport();
  });

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: mergeTranslations(enShared, enApp) }), { provide: SupportService, useValue: api }],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    const fixture = TestBed.createComponent(SupportAppointmentsComponent);
    fixture.componentRef.setInput('patientId', 'a1');
    el = fixture.nativeElement as HTMLElement;
    settle = async () => {
      for (let i = 0; i < 3; i++) {
        await fixture.whenStable();
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve, 0));
      }
    };
    await settle();
  };

  const click = async (testId: string): Promise<void> => {
    (el.querySelector(`[data-testid="${testId}"]`) as HTMLButtonElement).click();
    await settle();
  };

  it('Given_AnAccount_When_Shown_Then_NothingIsReadBeforeTheRequest', async () => {
    await create();

    expect(api.calls).toEqual([]);
    expect(el.textContent).toContain(enApp.supportAppointments.journal);
  });

  it('Given_Appointments_When_Requested_Then_OnlyDatePractitionerPlaceStatusAndCode', async () => {
    await create();

    await click('show-appointments');

    expect(api.calls).toEqual([{ id: 'a1', page: 1 }]);
    const headers = Array.from(el.querySelectorAll('th')).map((th) => th.textContent?.trim());
    const columns = enApp.supportAppointments.columns;
    expect(headers).toEqual([columns.date, columns.practitioner, columns.site, columns.status, columns.code]);
    const row = el.querySelector('tbody tr')!.textContent;
    expect(row).toContain('Dr Awa');
    expect(row).toContain('Cabinet Plateau');
    expect(row).toContain('RV-7K2');
    expect(row).toContain(enShared.ui.appointmentStatus.pending_payment);
    expect(row).not.toContain('FCFA');
  });

  it('Given_SeveralPages_When_NextThenPrevious_Then_ThosePagesAreRead', async () => {
    api.total = 41;
    await create();
    await click('show-appointments');

    await click('next-page');
    await click('previous-page');

    expect(api.calls.map((c) => c.page)).toEqual([1, 2, 1]);
  });

  it.each([
    ['an empty list', (): void => void ((api.items = []), (api.total = 0))],
    ['an unknown account', (): void => void (api.failure = new HttpErrorResponse({ status: 404, error: { code: 'appointment.patient_not_found' } }))],
  ])('Given_NoAppointment_When_Requested_Then_ANeutralMessage (%s)', async (_label, arrange) => {
    arrange();
    await create();

    await click('show-appointments');

    expect(el.textContent).toContain(enApp.supportAppointments.empty);
    expect(el.querySelector('[data-testid="error"]')).toBeNull();
  });

  it('Given_AFailure_When_Requested_Then_TheMessageIsShown', async () => {
    api.failure = new HttpErrorResponse({ status: 500 });
    await create();

    await click('show-appointments');

    expect(el.querySelector('[data-testid="error"]')?.textContent).toContain(enShared.httpError.server);
  });

  it('Given_ASmallScreen_When_TheRowsStackAsCards_Then_EachCellNamesItsColumnAndTheTableSemanticsRemain', async () => {
    await create();
    await click('show-appointments');

    const headers = [...el.querySelectorAll('th')].map((th) => th.textContent!.trim());
    expect([...el.querySelectorAll('tbody td')].map((td) => td.getAttribute('data-label'))).toEqual(headers);
    expect(el.querySelector('table')!.getAttribute('role')).toBe('table');
    expect(el.querySelectorAll('[role="rowgroup"]')).toHaveLength(2);
    expect(el.querySelectorAll('tr[role="row"]')).toHaveLength(2);
    expect(el.querySelectorAll('th[role="columnheader"]')).toHaveLength(5);
    expect(el.querySelectorAll('td[role="cell"]')).toHaveLength(5);
  });
});
