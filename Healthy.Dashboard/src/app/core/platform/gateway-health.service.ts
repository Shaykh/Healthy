import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

/** Matches Gateway `Program.cs` aggregated `/health` JSON response. */
export interface GatewayHealthResponse {
  status: string;
  totalDuration: number;
  entries: Record<
    string,
    {
      status: string;
      description: string;
      duration: number;
    }
  >;
}

export interface GatewayHealthWithLatency {
  body: GatewayHealthResponse;
  /** Browser round-trip time for the health request (ms). */
  roundTripMs: number;
}

@Injectable({ providedIn: 'root' })
export class GatewayHealthService {
  private readonly http = inject(HttpClient);

  /**
   * GET Gateway `/health` (aggregated backend probes).
   * Uses relative `/health` so the Gateway base URL interceptor applies.
   */
  getHealth(): Observable<GatewayHealthWithLatency> {
    const started = performance.now();
    return this.http.get<GatewayHealthResponse>('/health').pipe(
      map((body) => ({
        body,
        roundTripMs: Math.round(performance.now() - started),
      })),
    );
  }
}
