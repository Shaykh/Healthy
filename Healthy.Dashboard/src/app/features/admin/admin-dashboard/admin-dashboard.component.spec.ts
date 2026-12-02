import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { Observable, Subject, firstValueFrom, of, throwError } from 'rxjs';

import {
  GatewayHealthResponse,
  GatewayHealthService,
  GatewayHealthWithLatency,
} from '../../../core/platform/gateway-health.service';
import { provideTestTransloco } from '../../../testing/transloco-testing';
import { AdminDashboardComponent } from './admin-dashboard.component';

const EN = {
  httpError: { server: 'Server error: try again later.' },
  dashboard: {
    errors: { network: 'Network error', unreachable: 'Unable to reach Gateway /health.' },
    platform: {
      title: 'Platform health',
      intro: 'Intro',
      loading: 'Loading health…',
      loadingAria: 'Loading health',
      retry: 'Retry',
      overall: 'Overall',
      gatewayRtt: 'Gateway RTT',
      gatewayRttHint: 'Browser to Gateway',
      serverProbe: 'Server probe total',
      serverProbeHint: 'Reported by Gateway',
      backendsHeader: 'Backends',
      cluster: 'Cluster',
      status: 'Status',
      probeDuration: 'Probe duration',
      backendsEmpty: 'No backend reported.',
      refreshHealth: 'Refresh health',
    },
    kpi: { title: 'KPI', intro: 'Intro' },
    overview: { header: 'Overview', lead: 'Lead', li1: 'one', li2: 'two', li3: 'three' },
  },
};

const HEALTH: GatewayHealthResponse = {
  status: 'Healthy',
  totalDuration: 12.34,
  entries: {
    staff: { status: 'Degraded', description: 'slow', duration: 40.2 },
    billing: { status: 'Unhealthy', description: 'down', duration: 99.9 },
    patient: { status: 'Healthy', description: 'ok', duration: 3.4 },
  },
};

/** Faux service de santé : le résultat est piloté par le test (D2 : faux objet simple). */
class FakeHealth {
  calls = 0;
  result$: Observable<GatewayHealthWithLatency> = of({ body: HEALTH, roundTripMs: 48 });
  getHealth(): Observable<GatewayHealthWithLatency> {
    this.calls++;
    return this.result$;
  }
}

describe('AdminDashboardComponent (zoneless)', () => {
  let health: FakeHealth;
  let fixture: ComponentFixture<AdminDashboardComponent>;
  let component: AdminDashboardComponent;

  const create = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [provideTestTransloco({ en: EN }), { provide: GatewayHealthService, useValue: health }],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    fixture = TestBed.createComponent(AdminDashboardComponent);
    component = fixture.componentInstance;
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    health = new FakeHealth();
  });

  it('Given_PendingResponse_When_ResponseArrives_Then_ViewRefreshesWithoutManualChangeDetection', async () => {
    const pending = new Subject<GatewayHealthWithLatency>();
    health.result$ = pending;
    const el = await create();
    await fixture.whenStable();
    expect(el.querySelector('output.hd-loading')).not.toBeNull();

    pending.next({ body: HEALTH, roundTripMs: 48 });
    pending.complete();
    await fixture.whenStable();

    expect(el.querySelector('output.hd-loading')).toBeNull();
    expect(el.textContent).toContain('48 ms');
    expect(el.querySelectorAll('tr.mat-mdc-row').length).toBe(3);
  });

  it('Given_Health_When_Rendered_Then_BackendsAreSortedByNameWithStatusPills', async () => {
    const el = await create();
    await fixture.whenStable();

    const clusters = Array.from(el.querySelectorAll('code.hd-code-cell')).map((c) => c.textContent?.trim());
    expect(clusters).toEqual(['billing', 'patient', 'staff']);
    const severities = Array.from(el.querySelectorAll('tr.mat-mdc-row .hd-tag')).map((t) => t.getAttribute('data-severity'));
    expect(severities).toEqual(['danger', 'success', 'warn']);
    expect(el.querySelector('.hd-stat-card .hd-tag')?.getAttribute('data-severity')).toBe('success');
  });

  it('Given_Network_When_RequestFails_Then_ErrorCardIsShown', async () => {
    health.result$ = throwError(() => new HttpErrorResponse({ status: 0 }));
    const el = await create();
    await fixture.whenStable();

    expect(el.querySelector('.hd-error')?.textContent).toContain('Network error');
    expect(health.calls).toBe(1);
  });

  // REV-08-011 : une erreur HTTP autre que réseau affiche le message traduit, jamais le message technique d'Angular.
  it('Given_HttpError_When_RequestFails_Then_TranslatedStatusMessageIsShown', async () => {
    health.result$ = throwError(
      () => new HttpErrorResponse({ status: 502, statusText: 'Bad Gateway', url: 'http://localhost:5160/health' }),
    );
    const el = await create();
    await fixture.whenStable();

    const text = el.querySelector('.hd-error')?.textContent ?? '';
    expect(text).toContain('Server error: try again later.');
    expect(text).not.toContain('Http failure response');
  });

  // AN-07-05 (corrigée le 30/11/2026) : l'erreur est gérée dans `switchMap`, la souscription principale reste vivante.
  it('Given_Network_When_RequestFails_Then_RetryReloadsTheHealth', async () => {
    health.result$ = throwError(() => new HttpErrorResponse({ status: 0 }));
    const el = await create();
    await fixture.whenStable();

    expect(el.querySelector('.hd-error')?.textContent).toContain('Network error');
    expect(health.calls).toBe(1);

    health.result$ = of({ body: HEALTH, roundTripMs: 10 });
    (el.querySelector('button.hd-retry') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(health.calls).toBe(2);
    expect(el.querySelector('.hd-error')).toBeNull();
    expect(el.textContent).toContain('10 ms');
  });

  it('Given_RepeatedErrors_When_RefreshClicked_Then_ErrorStaysAndRetryRemainsPossible', async () => {
    health.result$ = throwError(() => new HttpErrorResponse({ status: 0 }));
    const el = await create();
    await fixture.whenStable();

    (el.querySelector('button.hd-retry') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(health.calls).toBe(2);
    expect(el.querySelector('.hd-error')?.textContent).toContain('Network error');
    expect(el.querySelector('button.hd-retry')).not.toBeNull();

    health.result$ = of({ body: HEALTH, roundTripMs: 10 });
    (el.querySelector('button.hd-retry') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(health.calls).toBe(3);
    expect(el.querySelector('.hd-error')).toBeNull();
  });

  it('Given_Loaded_When_RefreshClicked_Then_RequestsAgain', async () => {
    const el = await create();
    await fixture.whenStable();

    const refresh = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes('Refresh health'));
    refresh?.click();
    await fixture.whenStable();

    expect(health.calls).toBe(2);
  });

  it('Given_NoEntries_When_Rendered_Then_EmptyBackendsMessage', async () => {
    health.result$ = of({ body: { status: 'Healthy', totalDuration: 1, entries: {} }, roundTripMs: 5 });
    const el = await create();
    await fixture.whenStable();

    expect(el.textContent).toContain('No backend reported.');
  });

  it('Given_Statuses_When_Mapping_Then_SeverityFollowsHealthLevel', async () => {
    await create();

    expect(component.severityForStatus('Healthy')).toBe('success');
    expect(component.severityForStatus('DEGRADED')).toBe('warn');
    expect(component.severityForStatus('unhealthy')).toBe('danger');
    expect(component.severityForStatus('whatever')).toBe('secondary');
  });
});
