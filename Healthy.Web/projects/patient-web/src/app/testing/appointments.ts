import { Component, Provider } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import {
  Appointment,
  BookingConditions,
  getMyPatientProfile,
  listMyConsents,
  listMyDependents,
  ProfessionalPublicProfile,
  Slot,
} from '@healthy/shared/api';
import { AUTH_CONFIG } from '@healthy/shared/auth';
import { provideTestTransloco } from '@healthy/shared/i18n';
import { ConfirmOptions, ConfirmService } from '@healthy/shared/ui';

import { FakeApi, provideFakeApi } from './fake-api';
import { FakeNotifications, provideFakeNotifications } from './notifications';
import { ScreenHarness } from './screen-harness';
import { EN } from './translations';

@Component({ selector: 'hy-blank', template: '' })
export class BlankComponent {}

export const PROFILE: ProfessionalPublicProfile = {
  id: 'p-1',
  displayName: 'Dr Awa Kouassi',
  acts: [{ id: 'a-1', label: 'Consultation', feeXof: 15000, durationMinutes: 30, establishmentId: 'e-1', onlineBooking: true }],
  practiceSites: [{ id: 's-1', name: 'Cabinet Plateau', establishmentId: 'e-1', establishmentName: 'Clinique A', addressLine: 'Rue 12' }],
};

export const CONDITIONS: BookingConditions = {
  professionalId: 'p-1',
  siteId: 's-1',
  actId: 'a-1',
  actLabel: 'Consultation',
  durationMinutes: 30,
  feeXof: 15000,
  depositXof: 0,
  paymentModes: ['on_site'],
  freeCancellationHours: 24,
};

/** Instant à `hours` heures de maintenant, sans millisecondes. */
export const inHours = (hours: number): string => new Date(Math.floor(Date.now() / 1000) * 1000 + hours * 3_600_000).toISOString();

export const appointment = (over: Partial<Appointment> = {}): Appointment => ({
  id: 'r-1',
  code: 'RV-7K2',
  status: 'confirmed',
  professionalId: 'p-1',
  professionalDisplayName: 'Dr Awa Kouassi',
  establishmentId: 'e-1',
  siteId: 's-1',
  siteName: 'Cabinet Plateau',
  actId: 'a-1',
  actLabel: 'Consultation',
  patientId: 'me',
  start: inHours(72),
  end: inHours(72.5),
  cancellableFreeUntil: inHours(48),
  paymentMode: 'on_site',
  amountXof: 15000,
  ...over,
});

export const slot = (id: string, start: string, over: Partial<Slot> = {}): Slot => ({
  id,
  professionalId: 'p-1',
  siteId: 's-1',
  actId: 'a-1',
  start,
  end: start,
  state: 'free',
  ...over,
});

/** API d'un patient connecté et inscrit, avec une fille à charge. */
export const patientApi = (): FakeApi =>
  new FakeApi()
    .on(getMyPatientProfile, () => ({ id: 'me', firstName: 'Awa', lastName: 'Koné' }))
    .on(listMyConsents, () => ({ consentsComplete: true, items: [] }))
    .on(listMyDependents, () => [{ id: 'child', firstName: 'Aya', lastName: 'Koné' }]);

export interface Screen {
  ui: ScreenHarness;
  harness: RouterTestingHarness;
  router: Router;
  notifications: FakeNotifications;
  /** Dernière confirmation demandée. */
  confirmations: ConfirmOptions[];
}

/** Ouvre `url` avec les routes données, l'API factice et les traductions anglaises. */
export async function openScreen(api: FakeApi, routes: Routes, url: string, providers: Provider[] = []): Promise<Screen> {
  const notifications = new FakeNotifications();
  const confirmations: ConfirmOptions[] = [];
  TestBed.configureTestingModule({
    providers: [
      provideRouter([...routes, { path: '**', component: BlankComponent }]),
      provideTestTransloco({ en: EN }),
      provideFakeApi(api),
      provideFakeNotifications(notifications),
      { provide: ConfirmService, useValue: { confirm: (options: ConfirmOptions) => confirmations.push(options) } },
      { provide: AUTH_CONFIG, useValue: { enabled: false, url: '', realm: '', clientId: '' } },
      ...providers,
    ],
  });
  await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
  const harness = await RouterTestingHarness.create();
  await harness.navigateByUrl(url);
  const ui = new ScreenHarness(harness.fixture);
  await ui.settle();
  return { ui, harness, router: TestBed.inject(Router), notifications, confirmations };
}
