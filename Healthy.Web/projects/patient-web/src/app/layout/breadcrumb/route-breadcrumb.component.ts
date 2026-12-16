import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRouteSnapshot, NavigationEnd, Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { catchError, filter, map, of, startWith, switchMap } from 'rxjs';

import { BreadcrumbComponent, BreadcrumbItem } from '@healthy/shared/ui';

/** Élément du fil avant traduction : clé de traduction et adresse de la route. */
interface Crumb {
  key: string;
  url: string;
}

/**
 * Parcourt la route active de la racine à la feuille et retient chaque route qui déclare `data.breadcrumb` (clé de
 * traduction). La clé est lue sur la configuration de la route elle-même : un enfant à chemin vide hérite des `data` de son
 * parent sans composant (`establishment` puis `''`), ce qui doublerait l'élément.
 */
function crumbsOf(root: ActivatedRouteSnapshot): Crumb[] {
  const crumbs: Crumb[] = [];
  const segments: string[] = [];
  for (let route: ActivatedRouteSnapshot | null = root; route; route = route.firstChild) {
    segments.push(...route.url.map((segment) => segment.path));
    const key: unknown = route.routeConfig?.data?.['breadcrumb'];
    if (typeof key === 'string') {
      crumbs.push({ key, url: '/' + segments.join('/') });
    }
  }
  return crumbs;
}

/**
 * Fil d'Ariane de patient-web, construit depuis les `data.breadcrumb` des routes (RCT-12-12) : accueil, puis chaque niveau,
 * le dernier sans lien (page courante). Masqué sur l'accueil, où il ne montrerait que lui-même.
 */
@Component({
  selector: 'hy-route-breadcrumb',
  imports: [BreadcrumbComponent, TranslocoPipe],
  template: `
    @if (items().length > 0) {
      <app-ui-breadcrumb
        [items]="items()"
        [navAriaLabel]="'breadcrumb.navAria' | transloco"
        [homeAriaLabel]="'breadcrumb.home' | transloco"
      />
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RouteBreadcrumbComponent {
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);

  private readonly crumbs = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => crumbsOf(this.router.routerState.snapshot.root)),
    ),
    { initialValue: [] },
  );

  /**
   * Langue active une fois ses traductions chargées : `langChanges$` émet avant l'arrivée du fichier, les libellés calculés à
   * ce moment resteraient des clés brutes (même cause qu'AN-07-04 au back-office).
   */
  private readonly loadedLang = toSignal(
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

  readonly items = computed<BreadcrumbItem[]>(() => {
    this.loadedLang();
    const crumbs = this.crumbs();
    return crumbs.map((crumb, index) => ({
      label: this.transloco.translate(crumb.key),
      routerLink: index < crumbs.length - 1 ? crumb.url : undefined,
    }));
  });
}
