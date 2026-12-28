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
        path: 'establishment',
        data: { breadcrumb: 'breadcrumb.establishment' },
        children: [
          { path: '', pathMatch: 'full', component: BlankPageComponent },
          { path: 'members', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.members' } },
          { path: 'settings', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.settings' } },
        ],
      },
      { path: 'invitation/:token', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.invitation' } },
      { path: '**', component: BlankPageComponent, data: { breadcrumb: 'breadcrumb.notFound' } },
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

  it('Given_TheEstablishmentPage_When_Rendered_Then_TheEstablishmentLabelAppearsOnceAsTheCurrentPage', async () => {
    const el = await open('/establishment');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.establishment]);
    expect(el.querySelectorAll('.hd-breadcrumb__link').length).toBe(1);
  });

  it('Given_ANestedEstablishmentPage_When_Rendered_Then_TheEstablishmentLinksBackAndTheSubPageIsCurrent', async () => {
    const el = await open('/establishment/members');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.establishment, enPortal.breadcrumb.members]);
    const links = el.querySelectorAll('.hd-breadcrumb__link:not(.hd-breadcrumb__home)');
    expect(links.length).toBe(1);
    expect(links[0].getAttribute('href')).toBe('/establishment');
    expect(el.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe(enPortal.breadcrumb.members);
  });

  it('Given_ARouteWithParameters_When_Rendered_Then_OnlyItsLabelIsShown', async () => {
    const el = await open('/invitation/abc123?x=1');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.invitation]);
  });

  it('Given_AnUnknownAddress_When_Rendered_Then_TheTrailNamesTheMissingPage', async () => {
    const el = await open('/nowhere/at/all');

    expect(crumbs(el)).toEqual([enPortal.breadcrumb.notFound]);
  });

  it('Given_FrenchSelected_When_TheLanguageChanges_Then_TheTrailIsTranslated', async () => {
    const el = await open('/establishment/settings');

    transloco.setActiveLang('fr');
    await firstValueFrom(transloco.load('fr'));
    await fixture.whenStable();

    expect(crumbs(el)).toEqual([frPortal.breadcrumb.establishment, frPortal.breadcrumb.settings]);
  });

  it('Given_TheApplicationRoutes_When_Inspected_Then_EveryPageButHomeHasATranslatedBreadcrumbLabel', () => {
    const keys = breadcrumbKeys(appRoutes);

    expect(keys).toEqual([
      'breadcrumb.profile',
      'breadcrumb.establishment',
      'breadcrumb.members',
      'breadcrumb.acts',
      'breadcrumb.settings',
      'breadcrumb.agenda',
      'breadcrumb.availability',
      'breadcrumb.payments',
      'breadcrumb.invitation',
      'breadcrumb.notFound',
    ]);
    for (const key of keys) {
      expect(typeof lookup(enPortal, key), `${key} (en)`).toBe('string');
      expect(typeof lookup(frPortal, key), `${key} (fr)`).toBe('string');
    }
  });
});
