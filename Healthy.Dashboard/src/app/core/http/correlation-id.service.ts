import { Injectable } from '@angular/core';

/** Stable correlation ID per tab session for X-Correlation-ID (aligned with backend). */
@Injectable({ providedIn: 'root' })
export class CorrelationIdService {
  private readonly id =
    typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2)}`;

  getId(): string {
    return this.id;
  }
}
