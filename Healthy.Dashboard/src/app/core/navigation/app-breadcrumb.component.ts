import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { BreadcrumbModule } from 'primeng/breadcrumb';
import { filter } from 'rxjs';

import { BreadcrumbService } from './breadcrumb.service';

function normalizePath(url: string): string {
  const path = url.split('?')[0] || '/';
  if (path.length > 1 && path.endsWith('/')) {
    return path.slice(0, -1);
  }
  return path || '/';
}

function buildModel(path: string, detailLabel: string | null): MenuItem[] {
  const u = normalizePath(path);

  if (u === '/' || u === '') {
    return [];
  }
  if (u === '/patients') {
    return [{ label: 'Patients' }];
  }
  const patientMatch = /^\/patients\/([^/]+)$/.exec(u);
  if (patientMatch) {
    const id = patientMatch[1];
    return [
      { label: 'Patients', routerLink: '/patients' },
      { label: detailLabel ?? `Patient ${id}` },
    ];
  }
  if (u === '/access-denied') {
    return [{ label: 'Access denied' }];
  }
  return [];
}

@Component({
  selector: 'app-breadcrumb',
  imports: [BreadcrumbModule],
  templateUrl: './app-breadcrumb.component.html',
  styleUrl: './app-breadcrumb.component.scss',
})
export class AppBreadcrumbComponent {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breadcrumbSvc = inject(BreadcrumbService);

  private readonly path = signal(normalizePath(this.router.url));

  constructor() {
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        const p = normalizePath(this.router.url);
        this.path.set(p);
        // Detail labels (e.g. patient name) are re-set by the target feature after load.
        this.breadcrumbSvc.clearDetailLabel();
      });
  }

  readonly items = computed(() =>
    buildModel(this.path(), this.breadcrumbSvc.detailLabelReadonly()),
  );

  readonly home: MenuItem = {
    icon: 'pi pi-home',
    routerLink: '/',
  };
}
