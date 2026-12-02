import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, throwError } from 'rxjs';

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
   * Interroge le `/health` agrégé de la Gateway (URL relative, pour que l'intercepteur ajoute l'adresse de la Gateway).
   * La Gateway répond 503 dès qu'une sonde n'est pas saine, avec le détail par service dans le corps : cette réponse est
   * renvoyée comme un résultat (REV-08-011). Toute autre erreur, ou un 503 sans corps de santé, est propagée.
   */
  getHealth(): Observable<GatewayHealthWithLatency> {
    const started = performance.now();
    const withLatency = (body: GatewayHealthResponse): GatewayHealthWithLatency => ({
      body,
      roundTripMs: Math.round(performance.now() - started),
    });
    return this.http.get<GatewayHealthResponse>('/health').pipe(
      map(withLatency),
      catchError((err: unknown) =>
        err instanceof HttpErrorResponse && err.status === 503 && isHealthResponse(err.error)
          ? of(withLatency(err.error))
          : throwError(() => err),
      ),
    );
  }
}

/** Indique si un corps de réponse a la forme du `/health` agrégé (statut et sondes par service). */
function isHealthResponse(body: unknown): body is GatewayHealthResponse {
  if (!body || typeof body !== 'object') {
    return false;
  }
  const { status, entries } = body as { status?: unknown; entries?: unknown };
  return typeof status === 'string' && !!entries && typeof entries === 'object';
}
