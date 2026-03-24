import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, finalize, switchMap, tap } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { ProgressSpinnerModule } from 'primeng/progressspinner';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';

import {
  GatewayHealthResponse,
  GatewayHealthService,
} from '../../../core/platform/gateway-health.service';

function errorMessage(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return 'Network error — is the Gateway running and is gatewayUrl correct in src/environments/?';
    }
    return err.message || `HTTP ${err.status}`;
  }
  if (err && typeof err === 'object' && 'message' in err) {
    return String((err as { message?: string }).message);
  }
  return 'Unable to reach Gateway /health.';
}

@Component({
  selector: 'app-admin-dashboard',
  imports: [
    CardModule,
    ButtonModule,
    TagModule,
    ProgressSpinnerModule,
    TableModule,
    DecimalPipe,
  ],
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.scss',
})
export class AdminDashboardComponent {
  private readonly healthApi = inject(GatewayHealthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshTrigger = new Subject<void>();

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
        error: (err: unknown) => {
          this.health.set(null);
          this.healthRoundTripMs.set(null);
          this.error.set(errorMessage(err));
        },
      });

    this.refreshTrigger.next();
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
