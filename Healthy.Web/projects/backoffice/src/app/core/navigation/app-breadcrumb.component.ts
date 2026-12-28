import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { TranslocoService, TranslocoPipe } from '@jsverse/transloco';
import { catchError, filter, map, of, switchMap } from 'rxjs';

import { BreadcrumbItem, BreadcrumbComponent } from '@healthy/shared/ui';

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
): BreadcrumbItem[] {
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
  for (const section of ['verifications', 'suspensions', 'referentials', 'coverage', 'payments', 'support']) {
    if (u === `/${section}`) {
      return [{ label: t(`breadcrumb.${section}`) }];
    }
  }
  if (/^\/verifications\/[^/]+\/[^/]+$/.test(u)) {
    return [
      { label: t('breadcrumb.verifications'), routerLink: '/verifications' },
      { label: t('breadcrumb.verificationFile') },
    ];
  }
  if (/^\/payments\/[^/]+$/.test(u)) {
    return [{ label: t('breadcrumb.payments'), routerLink: '/payments' }, { label: t('breadcrumb.paymentDetail') }];
  }
  if (u === '/access-denied') {
    return [{ label: t('breadcrumb.accessDenied') }];
  }
  return [];
}

@Component({
  selector: 'app-breadcrumb',
  imports: [BreadcrumbComponent, TranslocoPipe],
  templateUrl: './app-breadcrumb.component.html',
  styleUrl: './app-breadcrumb.component.scss',
})
export class AppBreadcrumbComponent {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breadcrumbSvc = inject(BreadcrumbService);
  private readonly transloco = inject(TranslocoService);

  private readonly path = signal(normalizePath(this.router.url));

  /**
   * Langue active **une fois ses traductions chargées**. `langChanges$` n'émet qu'au changement de langue, avant l'arrivée
   * du fichier de traduction : les libellés calculés à ce moment restaient des clés brutes (AN-07-04). On recalcule donc
   * à la fin du chargement (immédiat si la langue est déjà en cache). Un échec de chargement est absorbé dans le
   * `switchMap` : le fil d'Ariane retombe sur les libellés par défaut sans lever d'erreur et le flux reste vivant.
   */
  private readonly langTick = toSignal(
    this.transloco.langChanges$.pipe(
      switchMap((lang) =>
        this.transloco.load(lang).pipe(
          map(() => lang),
          catchError(() => of(lang)),
        ),
      ),
    ),
    { initialValue: null },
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
}
