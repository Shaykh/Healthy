import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '@healthy/shared/i18n';
import enPortal from '../../../../public/i18n/en.json';
import frPortal from '../../../../public/i18n/fr.json';
import { routes as appRoutes } from '../../app.routes';
import { RouteBreadcrumbComponent } from './route-breadcrumb.component';

@Component({ template: '' })
class BlankPageComponent {}

/** Même forme que les routes de l'application (parent sans composant, enfant vide), sans gardes ni chargement différé. */
const routes: Routes = [
  {
    path: '',
    children: [
      { path: '', pathMatch: 'full', component: BlankPageComponent },
      { path: 'profile', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.profile' } },
      {
        path: 'consents',
        data: { breadcrumb: 'breadcrumb.consents' },
        children: [
          { path: '', pathMatch: 'full', component: BlankPageComponent },
          { path: 'dependents', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.dependents' } },
          { path: 'deletion', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.accountDeletion' } },
        ],
      },
      { path: 'detail/:id', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.dependents' } },
      { path: '**', component: BlankPageComponent },
    ],
  },
];

/** Clés `breadcrumb` déclarées par les routes de l'application, à toute profondeur. */
function breadcrumbKeys(list: Routes): string[] {
  return list.flatMap((route) => [
    ...(typeof route.data?.['breadcrumb'] === 'string' ? [route.data['breadcrumb'] as string] : []),
    ...breadcrumbKeys(route.children ?? []),
  ]);
}

function lookup(dictionary: unknown, key: string): unknown {
  return key.split('.').reduce<unknown>((node, part) => (node as Record<string, unknown> | undefined)?.[part], dictionary);
}

describe('RouteBreadcrumbComponent', () => {
  let fixture: ComponentFixture<RouteBreadcrumbComponent>;
  let router: Router;
  let transloco: TranslocoService;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideTestTransloco({ en: enPortal, fr: frPortal })],
    });
    transloco = TestBed.inject(TranslocoService);
    await firstValueFrom(transloco.load('en'));
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(RouteBreadcrumbComponent);
  });

  const open = async (url: string): Promise<HTMLElement> => {
    await router.navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const crumbs = (el: HTMLElement): string[] =>
    Array.from(el.querySelectorAll('.hd-breadcrumb__item'))
      .slice(1)
      .map((item) => item.textContent?.replace('chevron_right', '').trim() ?? '');

  it('Given_TheHomePage_When_Rendered_Then_NoBreadcrumbIsShown', async () => {
    const el = await open('/');

    expect(el.querySelector('nav')).toBeNull();
  });

  it('Given_ATopLevelPage_When_Rendered_Then_TheTrailIsHomeThenTheCurrentPage', async () => {
    const el = await open('/profile');

    expect(el.querySelector('nav')?.getAttribute('aria-label')).toBe(enPortal.breadcrumb.navAria);
    expect(el.querySelector('.hd-breadcrumb__home')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('.hd-breadcrumb__home')?.getAttribute('aria-label')).toBe(enPortal.breadcrumb.home);
    expect(crumbs(el)).toEqual([enPortal.breadcrumb.profile]);
    expect(el.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe(enPortal.breadcrumb.profile);
  });

  it('Given_AParentPageWithAnEmptyChild_When_Rendered_Then_TheLabelAppearsOnceAsTheCurrentPage', async () => {
    const el = await open('/consents');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.consents]);
    expect(el.querySelectorAll('.hd-breadcrumb__link').length).toBe(1);
  });

  it('Given_ANestedPage_When_Rendered_Then_TheParentLinksBackAndTheSubPageIsCurrent', async () => {
    const el = await open('/consents/dependents');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.consents, enPortal.breadcrumb.dependents]);
    const links = el.querySelectorAll('.hd-breadcrumb__link:not(.hd-breadcrumb__home)');
    expect(links.length).toBe(1);
    expect(links[0].getAttribute('href')).toBe('/consents');
    expect(el.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe(enPortal.breadcrumb.dependents);
  });

  it('Given_ARouteWithParameters_When_Rendered_Then_OnlyItsLabelIsShown', async () => {
    const el = await open('/detail/abc123?x=1');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.dependents]);
  });

  it('Given_ARouteWithoutLabel_When_Rendered_Then_NoBreadcrumbIsShown', async () => {
    const el = await open('/nowhere/at/all');

    expect(el.querySelector('nav')).toBeNull();
  });

  it('Given_FrenchSelected_When_TheLanguageChanges_Then_TheTrailIsTranslated', async () => {
    const el = await open('/consents/deletion');

    transloco.setActiveLang('fr');
    await firstValueFrom(transloco.load('fr'));
    await fixture.whenStable();

    expect(crumbs(el)).toEqual([frPortal.breadcrumb.consents, frPortal.breadcrumb.accountDeletion]);
  });

  it('Given_TheApplicationRoutes_When_Inspected_Then_EveryPageButHomeHasATranslatedBreadcrumbLabel', () => {
    const keys = breadcrumbKeys(appRoutes);

    // Les cinq écrans de l'annuaire (itération 14) s'ajoutent aux quatre écrans du compte.
    expect(keys).toEqual([
      'breadcrumb.search',
      'breadcrumb.professional',
      'breadcrumb.establishment',
      'breadcrumb.coverage',
      'breadcrumb.favorites',
      'breadcrumb.appointments',
      'breadcrumb.booking',
      'breadcrumb.offer',
      'breadcrumb.appointment',
      'breadcrumb.payment',
      'breadcrumb.payments',
      'breadcrumb.notifications',
      'breadcrumb.preferences',
      'breadcrumb.profile',
      'breadcrumb.dependents',
      'breadcrumb.consents',
      'breadcrumb.accountDeletion',
    ]);
    for (const key of keys) {
      expect(typeof lookup(enPortal, key), `${key} (en)`).toBe('string');
      expect(typeof lookup(frPortal, key), `${key} (fr)`).toBe('string');
    }
  });
});
