import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { TranslocoService, TranslocoPipe } from '@jsverse/transloco';
import { MenuItem } from 'primeng/api';
import { BreadcrumbModule } from 'primeng/breadcrumb';
import { filter, startWith } from 'rxjs';

import { BreadcrumbService } from './breadcrumb.service';

function normalizePath(url: string): string {
  const path = url.split('?')[0] || '/';
  if (path.length > 1 && path.endsWith('/')) {
    return path.slice(0, -1);
  }
  return path || '/';
}

function buildModel(
  path: string,
  detailLabel: string | null,
  t: (key: string, params?: Record<string, string>) => string,
): MenuItem[] {
  const u = normalizePath(path);

  if (u === '/' || u === '') {
    return [];
  }
  if (u === '/patients') {
    return [{ label: t('breadcrumb.patients') }];
  }
  if (u === '/staff') {
    return [{ label: t('breadcrumb.staff') }];
  }
  const staffMatch = /^\/staff\/([^/]+)$/.exec(u);
  if (staffMatch) {
    const id = staffMatch[1];
    return [
      { label: t('breadcrumb.staff'), routerLink: '/staff' },
      { label: detailLabel ?? t('breadcrumb.staffFallback', { id }) },
    ];
  }
  const patientMatch = /^\/patients\/([^/]+)$/.exec(u);
  if (patientMatch) {
    const id = patientMatch[1];
    return [
      { label: t('breadcrumb.patients'), routerLink: '/patients' },
      { label: detailLabel ?? t('breadcrumb.patientFallback', { id }) },
    ];
  }
  if (u === '/access-denied') {
    return [{ label: t('breadcrumb.accessDenied') }];
  }
  return [];
}

@Component({
  selector: 'app-breadcrumb',
  imports: [BreadcrumbModule, TranslocoPipe],
  templateUrl: './app-breadcrumb.component.html',
  styleUrl: './app-breadcrumb.component.scss',
})
export class AppBreadcrumbComponent {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breadcrumbSvc = inject(BreadcrumbService);
  private readonly transloco = inject(TranslocoService);

  private readonly path = signal(normalizePath(this.router.url));

  private readonly langTick = toSignal(
    this.transloco.langChanges$.pipe(startWith(this.transloco.getActiveLang())),
    { initialValue: this.transloco.getActiveLang() },
  );

  constructor() {
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        const p = normalizePath(this.router.url);
        this.path.set(p);
        this.breadcrumbSvc.clearDetailLabel();
      });
  }

  readonly items = computed(() => {
    this.langTick();
    return buildModel(this.path(), this.breadcrumbSvc.detailLabelReadonly(), (key, params) =>
      this.transloco.translate(key, params),
    );
  });

  readonly home: MenuItem = {
    icon: 'pi pi-home',
    routerLink: '/',
  };
}
