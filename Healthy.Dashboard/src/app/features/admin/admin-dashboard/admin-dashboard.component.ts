import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { EMPTY, Subject, catchError, finalize, switchMap, tap } from 'rxjs';

import { httpErrorDetail } from '../../../core/http/http-error.util';
import {
  GatewayHealthResponse,
  GatewayHealthService,
} from '../../../core/platform/gateway-health.service';

@Component({
  selector: 'app-admin-dashboard',
  imports: [
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTableModule,
    DecimalPipe,
    TranslocoPipe,
  ],
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.scss',
})
export class AdminDashboardComponent {
  private readonly healthApi = inject(GatewayHealthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly transloco = inject(TranslocoService);
  private readonly refreshTrigger = new Subject<void>();

  /** Colonnes du tableau des sondes. */
  readonly backendColumns = ['cluster', 'status', 'probe'];

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly health = signal<GatewayHealthResponse | null>(null);
  readonly healthRoundTripMs = signal<number | null>(null);

  readonly backendRows = computed(() => {
    const h = this.health();
    if (!h?.entries) {
      return [] as { key: string; status: string; description: string; duration: number }[];
    }
    return Object.entries(h.entries)
      .map(([key, v]) => ({
        key,
        status: v.status,
        description: v.description,
        duration: v.duration,
      }))
      .sort((a, b) => a.key.localeCompare(b.key));
  });

  constructor() {
    this.refreshTrigger
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set(null);
        }),
        switchMap(() =>
          this.healthApi.getHealth().pipe(
            catchError((err: unknown) => {
              this.health.set(null);
              this.healthRoundTripMs.set(null);
              this.error.set(this.formatHealthError(err));
              return EMPTY;
            }),
            finalize(() => this.loading.set(false)),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ body, roundTripMs }) => {
          this.health.set(body);
          this.healthRoundTripMs.set(roundTripMs);
        },
      });

    this.refreshTrigger.next();
  }

  private formatHealthError(err: unknown): string {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 0) {
        return this.transloco.translate('dashboard.errors.network');
      }
      // REV-08-011 : message traduit selon le statut, jamais le message technique d'Angular (« Http failure response… »).
      return httpErrorDetail(err, this.transloco);
    }
    if (err && typeof err === 'object' && 'message' in err) {
      return String((err as { message?: string }).message);
    }
    return this.transloco.translate('dashboard.errors.unreachable');
  }

  refreshHealth(): void {
    this.refreshTrigger.next();
  }

  severityForStatus(status: string): 'success' | 'warn' | 'danger' | 'secondary' {
    const s = status.toLowerCase();
    if (s === 'healthy') {
      return 'success';
    }
    if (s === 'degraded') {
      return 'warn';
    }
    if (s === 'unhealthy') {
      return 'danger';
    }
    return 'secondary';
  }
}
