import { Injectable, signal } from '@angular/core';

/**
 * Optional label for the last breadcrumb segment (e.g. patient full name on detail route).
 */
@Injectable({ providedIn: 'root' })
export class BreadcrumbService {
  private readonly detailLabel = signal<string | null>(null);

  /** Read-only; use setDetailLabel / clearDetailLabel from features. */
  readonly detailLabelReadonly = this.detailLabel.asReadonly();

  setDetailLabel(label: string | null): void {
    this.detailLabel.set(label?.trim() ? label.trim() : null);
  }

  clearDetailLabel(): void {
    this.detailLabel.set(null);
  }
}
